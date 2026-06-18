# Development

## Prerequisites

- .NET 8 SDK
- Node.js 20+
- Python 3.12 or 3.13
- PostgreSQL 16
- Docker and Docker Compose for the fastest full-stack start

## Common commands

Frontend:

```bash
cd frontend
npm ci
npm run typecheck
npm test
npm run build
```

API:

```bash
dotnet tool restore
dotnet build api/ModelForge.Api/ModelForge.Api.csproj
dotnet test api/ModelForge.Api.Tests/ModelForge.Api.Tests.csproj
```

Worker:

```bash
python3 -m pip install -e 'worker[dev]'
python3 -m pytest worker/tests
python3 -m compileall worker/app
```

## Environment variables

Key values used across the stack:

- `ConnectionStrings__Database` or `DATABASE_CONNECTION_STRING`
- `Jwt__Secret`
- `Encryption__Key`
- `Application__FrontendUrl`
- `Application__DemoUserEmail`
- `Application__DemoUserPassword`
- `WORKER_CONCURRENCY`
- `WORKER_POLL_INTERVAL`
- `MAX_BENCHMARK_RETRIES`

## Migrations

Create a new migration:

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add <MigrationName> --project api/ModelForge.Api/ModelForge.Api.csproj --startup-project api/ModelForge.Api/ModelForge.Api.csproj
```

Apply migrations:

```bash
dotnet tool run dotnet-ef database update --project api/ModelForge.Api/ModelForge.Api.csproj --startup-project api/ModelForge.Api/ModelForge.Api.csproj
```
