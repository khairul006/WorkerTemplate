namespace WorkerTemplate.Configs;

public class ApplicationSettings
{
    // This is example of application settings, you can add your own settings here based on your application needs.
    // Base URL of the external API that TxnService calls
    public string ApiUrl { get; set; } = "";
    public bool? IgnoreServerCert { get; set; } = true;
}