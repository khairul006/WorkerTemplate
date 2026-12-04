using Azure.Identity;
using Microsoft.Extensions.Hosting.WindowsServices;
using Serilog;
using System.Reflection;
using System.Runtime.InteropServices;
using WorkerTemplate.Configs;
using WorkerTemplate.Interfaces;
using WorkerTemplate.Providers;
using WorkerTemplate.Services;
using WorkerTemplate.Workers;


namespace WorkerTemplate;

public class Program
{
    public static int Main(string[] args)
    {
        // Config file path by priority in 1) /app/config/appsettings.json (Azure) 2) /appsettings.json (on-prem)
        string configPath = File.Exists("/app/config/appsettings.json")
            ? "/app/config/appsettings.json"
            : Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        if (File.Exists(configPath))
        {
            var fi = new FileInfo(configPath);
            Console.WriteLine($"[BOOT] Using file: {fi.FullName}, Size={fi.Length} bytes, LastWriteTimeUtc={fi.LastWriteTimeUtc}");
        }
        else
        {
            Console.WriteLine($"[BOOT-FATAL] configPath resolved to {configPath} but file does not exist!");
            return 1;
        }

        // Setup Serilog to read from appsettings.json BEFORE Host is built
        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(new ConfigurationBuilder()
                .AddJsonFile(configPath, optional: false, reloadOnChange: true)
                .Build())
            .CreateLogger();

        try
        {
            var assembly = Assembly.GetEntryAssembly();
            var serviceName = assembly?.GetName().Name;
            var version = assembly?.GetName().Version;

            Log.Information("Starting service {ServiceName}, version {Version}", serviceName, version);
            Log.Information("Using config file: {ConfigPath}", configPath);

            var builder = Host.CreateDefaultBuilder(args)
               .ConfigureAppConfiguration((hostContext, config) =>
               {
                   config.Sources.Clear(); // optional: drop the default appsettings.json/env-specific/env-var chain if you want configPath to be authoritative
                   config.AddJsonFile(configPath, optional: false, reloadOnChange: true);
                   config.AddEnvironmentVariables(); // keep env var overrides if you use them

                   // Azure only: set KeyVault__Uri to load secrets; secret "PostgreSQL--Password" overrides PostgreSQL:Password
                   var bootConfig = config.Build();
                   var keyVaultUri = bootConfig["KeyVault:Uri"];
                   if (!string.IsNullOrWhiteSpace(keyVaultUri))
                   {
                       // ClientId = user-assigned managed identity; empty falls back to AZURE_CLIENT_ID env var or system-assigned identity
                       var credentialOptions = new DefaultAzureCredentialOptions();
                       var clientId = bootConfig["KeyVault:ClientId"];
                       if (!string.IsNullOrWhiteSpace(clientId))
                           credentialOptions.ManagedIdentityClientId = clientId;

                       config.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential(credentialOptions));
                   }
               })
               .UseSerilog()
               .UseConsoleLifetime()
               .ConfigureServices((hostContext, services) =>
               {
                   // Bind settings sections
                   services.Configure<RabbitMQSettings>(hostContext.Configuration.GetSection("RabbitMQ"));
                   services.Configure<PostgreSQLSettings>(hostContext.Configuration.GetSection("PostgreSQL"));
                   services.Configure<RedisSettings>(hostContext.Configuration.GetSection("Redis"));
                   services.Configure<ElasticSearchSettings>(hostContext.Configuration.GetSection("ElasticSearch"));
                   services.Configure<ApplicationSettings>(hostContext.Configuration.GetSection("Application"));

                   // Add core services (shared)
                   services.AddSingleton<IRabbitMQService, RabbitMQService>();
                   services.AddSingleton<IPostgresService, PostgresService>();
                   services.AddSingleton<IRedisService, RedisService>();

                   // Turn into a Transient service so it's isolated per message
                   services.AddTransient<IDemoRetryService, DemoRetryService>();
                   services.AddTransient<IPersistorService, PersistorService>();

                   // Register HttpClient directly mapping the Interface to the Service implementation
                   var appSettings = hostContext.Configuration.GetSection("Application").Get<ApplicationSettings>();

                   HttpClientHandler CreateApiHandler()
                   {
                       var handler = new HttpClientHandler();
                       if (appSettings?.IgnoreServerCert == true)
                       {
                           handler.ServerCertificateCustomValidationCallback =
                               HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
                       }
                       return handler;
                   }

                   // Typed HttpClient is transient: TxnService calls the external API
                   services.AddHttpClient<ITxnService, TxnService>()
                       .ConfigurePrimaryHttpMessageHandler(CreateApiHandler);

                   // Typed HttpClient, transient: never also register it as a singleton, which would hold one HttpClient forever
                   services.AddHttpClient<IElasticSearchService, ElasticSearchService>();

                   // Read queue config directly from hostContext
                   var queues = hostContext.Configuration.GetSection("RabbitMQ:Default:Queues");

                   var clientEnabled = queues.GetValue<bool>("Client:Enabled");
                   var persistorEnabled = queues.GetValue<bool>("Persistor:Enabled");
                   var demoRetryEnabled = queues.GetValue<bool>("DemoRetry:Enabled");

                   if (clientEnabled)
                       services.AddHostedService<ClientWorker>();

                   if (persistorEnabled)
                       services.AddHostedService<PersistorWorker>();

                   if (demoRetryEnabled)
                       services.AddHostedService<DemoRetryWorker>();

                   // Timer worker, no queue
                   services.AddHostedService<DemoWorker>();
               });

            if (!System.Diagnostics.Debugger.IsAttached && RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                builder.UseWindowsService();
            }

            var host = builder.Build();

            // A worker that throws stops the host, but Run() still returns normally; keep the workers to check afterwards
            var workers = host.Services.GetServices<IHostedService>().OfType<BackgroundService>().ToList();
            string FailedWorkers() => string.Join(", ", workers.Where(w => w.ExecuteTask?.IsFaulted == true).Select(w => w.GetType().Name));

            // Windows service: the service reports "stopped" with exit code 0 before Run() returns, so Windows recovery
            // never sees the failure. Exit here instead: workers have already stopped cleanly, "stopped" is not reported yet.
            // Windows service only: elsewhere Main returns 1 below, after the full shutdown that also closes connections cleanly.
            if (WindowsServiceHelpers.IsWindowsService())
            {
                host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopped.Register(() =>
                {
                    var failed = FailedWorkers();
                    if (failed.Length == 0)
                        return;

                    Log.Fatal("Windows service stopping because worker(s) failed: {Workers}", failed);
                    Log.CloseAndFlush();
                    Environment.Exit(1);
                });
            }

            host.Run();

            var failedWorkers = FailedWorkers();
            if (failedWorkers.Length > 0)
            {
                Log.Fatal("Service stopped because worker(s) failed: {Workers}", failedWorkers);
                return 1;
            }
            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application failed to start correctly.");
            // Non-zero so Docker and Azure see the failure
            return 1;
        }
        finally
        {
            Log.CloseAndFlush(); // Always flush Serilog
        }
    }
}
