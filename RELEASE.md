# Release Notes

## Version 1.0.0 - [Release Date: 2026-12-04]

The first versioned release of the worker template, brought in line with the structure of Teras.Lp.Mbb.Client.

### ✨ Features

- **Solution layout**: The worker lives in its own `WorkerTemplate/` folder under `WorkerTemplate.sln`, so a test project (`WorkerTemplate.Tests/`) can sit next to it. `dotnet new WorkerTemplate` now creates the whole solution.
- **Azure Key Vault**: Secrets load from Key Vault when `KeyVault:Uri` is set. A secret named `PostgreSQL--Password` overrides `PostgreSQL:Password`.
- **Worker switches**: `ClientWorker` and `DemoRetryWorker` run only when `RabbitMQ:Default:Queues:Client:Enabled` / `DemoRetry:Enabled` is `true`.
- **Windows publish profile**: `WinX64.pubxml` builds one self-contained `.exe`. Run `dotnet publish WorkerTemplate/WorkerTemplate.csproj -p:PublishProfile=WinX64`.
- **Docker**: `Dockerfile`, `.dockerignore` and `docker-compose.yaml`. `appsettings.json` is never baked into the image; it is mounted at runtime.

### 🔧 Changes

- **Exit codes**: The service exits with code 1 when the config file is missing, startup fails or a worker fails, so Docker, Azure and Windows service recovery can restart it.
- **Elasticsearch client**: `ElasticSearchService` now implements `IElasticSearchService` and is registered only as a typed `HttpClient`. The extra singleton registration, which kept one `HttpClient` forever, is removed.
- **Workers**: Queue workers wait with `Task.Delay(Timeout.Infinite)` instead of waking every second, and no longer dispose the shared `IRabbitMQService` when they stop.
- **Logging**: The consumed message body is logged at Debug instead of Information.
- **Publish**: `appsettings.json` is no longer copied to the publish folder; `appsettings.json.example` is shipped instead.
- **Version**: The app version is `<Version>` in `WorkerTemplate.csproj` and is logged at startup.
- **Cleanup**: Unused `using` lines are removed.

### 🐛 Fixes

- **Retry queues**: A retry queue that fails to be created now stops startup. Before, the worker kept consuming and RabbitMQ silently dropped every message retried into the missing queue.
- **Elasticsearch errors**: The HTTP status is checked before the body is parsed, so a proxy error page no longer hides the status code. Wrapped exceptions keep the original as `InnerException`, and `UpdateDocumentAsync` now passes the cancellation token.
- **Date format**: `CanonicalDateTimeOffsetConverter` writes dates with the invariant culture, so the output no longer depends on the server's regional settings.

### ⚙️ Config (`appsettings.json`)

- Add `KeyVault.Uri` and `KeyVault.ClientId` (leave empty outside Azure).
- Add `RabbitMQ.Default.Queues.Client` and `RabbitMQ.Default.Queues.DemoRetry`, each with `Enabled`, `QueueName` and `Prefetch`.
- Add `Security.Mbb` (`Algorithm`, `SigningKey`, `EncryptionKey`), used by `TxnService`.
