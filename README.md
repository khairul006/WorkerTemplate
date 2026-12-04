# WorkerTemplate

A basic C# Worker Service template designed for backend processing, with built-in support for common messaging, database, and caching technologies
This project provides a simple starting point for building background workers that consume messages, process data, and store results in a database.

> ⚠️ **Note:** This is a **template**, not a complete, ready-to-deploy application. It builds successfully out of the box, but anyone using it should modify the services and models according to their own project needs and requirements.

---

## Features

- ✅ RabbitMQ connection handling
- ✅ PostgreSQL connection handling
- ✅ Oracle connection handling
- ✅ Microsoft SQL Server connection handling
- ✅ Redis connection handling
- ✅ ElasticSearch API Request handling
- ✅ Basic publish and subscribe messaging
- ✅ Message consumption and data insertion into PostgreSQL
- ✅ HMAC SHA256 hashing utility for signature verification and authentication
- ✅ Optional Azure Key Vault secrets: set `KeyVault:Uri` (and `KeyVault:ClientId` for a user-assigned identity); secret `PostgreSQL--Password` overrides `PostgreSQL:Password`
- ✅ Queue workers switched on/off with `RabbitMQ:Default:Queues:<Key>:Enabled` (`Client`, `Persistor`)
- ✅ Example flow: `ClientWorker` posts each message to an API and publishes the result; `PersistorWorker` saves it to the `txn` table (`WorkerTemplate/Seed/txn.sql`)
- ✅ Timer worker `DemoSyncWorker`: runs a job at startup, then every `Application:DemoSync:SyncInterval` (on/off with `Application:DemoSync:SyncEnabled`)
- ✅ Non-zero exit code when startup or a worker fails, so Docker, Azure and Windows service recovery see it
- ✅ Clean structure suitable for extension into production services

---

## Use Case

This template is suitable for:

- Background processing services
- Message-driven architectures
- Queue-based data processing
- Integration services between systems

---

## Example Project Flow

1. Worker connects to RabbitMQ.
2. Messages are published or consumed from configured queues.
3. Incoming messages are processed.
4. Data is inserted into PostgreSQL.
5. Optional signature verification using HMAC SHA256.

---

## Requirements

- .NET (Worker Service)
- RabbitMQ
- PostgreSQL
- Oracle
- Microsoft SQL Server
- Redis

---

## Getting Started

1. Clone the repository

   ```bash
   git clone https://github.com/khairul006/WorkerTemplate.git
   ```

2. Configure database and RabbitMQ settings in `WorkerTemplate/appsettings.json` (copy it from `WorkerTemplate/appsettings.json.example`)

3. Run the worker service from the repository root:

   ```bash
   dotnet run --project WorkerTemplate
   ```

### Project Structure

```text
WorkerTemplate.sln          solution, one folder per project
WorkerTemplate/             the worker service (Configs, Interfaces, Models, Providers, Services, Utils, Workers)
WorkerTemplate.Tests/       xUnit tests, mirrors WorkerTemplate/ (not added yet)
.template.config/           dotnet new template definition, covers the whole solution
```

---

## Register .NET Worker Template

After cloning or pulling this repository, register the template with your local .NET CLI.

1. Go to the repository root (the folder holding `.template.config`)

   ```powershell
   cd WorkerTemplate
   ```

2. Register the template

   ```powershell
   dotnet new install . --force
   ```

   > Use `--force` to replace an existing installation with the latest version.

3. Verify the template

   ```powershell
   dotnet new list
   ```

   You should see:

   ```text
   Template Name          Short Name       Language  Tags
   ---------------------  ---------------  --------  ---------------
   TERAS Worker Template  WorkerTemplate   [C#]      Worker/Template
   ```

4. Create a new Worker Service

   ```powershell
   dotnet new WorkerTemplate -n MyWorker
   ```

The template is now registered and ready to use.

---

## Versioning

This project uses the version specified in `WorkerTemplate/WorkerTemplate.csproj` under the `<Version>` element. Release notes are in [RELEASE.md](./RELEASE.md).

Make sure to update this version whenever changes are made that require a new Docker image or release.

---

## Dockerize

To build and push the Docker image:

```powershell
# Set the version manually. Ensure it matches the Version in WorkerTemplate.csproj
$env:APP_VERSION="1.0.0"

# Build and push the Docker image
docker compose build --push
```

Set your registry in the `image` line of `docker-compose.yaml` before pushing.

The image does not contain `appsettings.json` (it holds passwords and keys). Mount it at runtime:
- Azure: `/app/config/appsettings.json`
- Docker Compose: put it in `./data/appsettings.json`; `docker-compose.yaml` mounts it read-only at `/app/appsettings.json`

---

## Windows Deployment

### Publish
This packages the project into a single self-contained executable (no .NET runtime needed on the server). The settings live in the publish profile `WorkerTemplate/Properties/PublishProfiles/WinX64.pubxml` (`win-x64`, self-contained, single file, no `.pdb`). Run the following command from the repository root:

```powershell
dotnet publish WorkerTemplate/WorkerTemplate.csproj -p:PublishProfile=WinX64
```

This will generate the following output:

```text
publish/WorkerTemplate
  |__ WorkerTemplate.exe
  |__ appsettings.json.example
  |__ aspnetcorev2_inprocess.dll
  |__ Microsoft.Data.SqlClient.SNI.dll
```

`appsettings.json` is **not** published. It holds credentials and each server keeps its own copy, so a redeploy never overwrites the server's config.

### Deploy and Register Windows Service
Copy the published files to the target location on the server:
```text
F:\Services\WorkerTemplate\
```

First deployment only: copy `appsettings.json.example` to `appsettings.json` in the same folder and fill in the values.
- Set the Serilog file sink `path` to an absolute path, e.g. `F:/Services/WorkerTemplate/Logs/worker-.log`. A Windows service starts in `C:\Windows\System32`, so the relative `Logs/worker-.log` would write there.
- Leave `KeyVault.Uri` empty; Key Vault is for Azure only.

Open **PowerShell as Administrator**, then run:
```powershell
sc.exe create WorkerTemplate binPath= "F:\Services\WorkerTemplate\WorkerTemplate.exe" start= auto

# Restart automatically 60 seconds after a crash (failure counter resets after 1 day)
sc.exe failure WorkerTemplate reset= 86400 actions= restart/60000/restart/60000/restart/60000
```

When a worker fails, the service exits with code 1, so these recovery actions restart it.

Start the service:

```powershell
Start-Service WorkerTemplate
```

Check that it's running:

```powershell
Get-Service WorkerTemplate
```

### Upgrade
Stop the service, replace only `WorkerTemplate.exe` (keep the server's `appsettings.json`), then start it again:

```powershell
Stop-Service WorkerTemplate
# copy the new WorkerTemplate.exe into F:\Services\WorkerTemplate\
Start-Service WorkerTemplate
```

Check the version on the `.exe` (Properties → Details) or in the startup log line.

---

## Notes

This project is intended as a **starter template**, not a complete framework. It compiles and runs successfully as-is, but the services and models included are only examples.

Before using it in a real project, you should:

- Replace the sample services and models with ones that match your own business logic
- Remove any unnecessary or unused components
- Adjust configuration (PostgreSQL, RabbitMQ, Redis) to match your environment

The template is designed to be flexible and adaptable for various backend processing needs.

## Contributor
- Jack of all trades - [Naisu](mailto:khairulzamidi2000@gmail.com)