# Architecture

## Services

- `frontend/`: SPA for dashboards, model management, suite editing, benchmark orchestration, reports, and playground flows.
- `api/ModelForge.Api/`: REST API, auth, validation, database access, report generation, and SignalR hub publishing.
- `worker/`: asynchronous benchmark executor that claims queued jobs from PostgreSQL, calls providers, evaluates responses, and updates run aggregates.
- `postgres`: system of record for users, models, suites, runs, jobs, results, provider logs, settings, and audit entries.

## Request flow

1. The frontend authenticates through the API and stores only HTTP-only cookies.
2. The API creates a benchmark run, snapshots the selected models, and enqueues benchmark jobs in PostgreSQL.
3. The worker claims jobs with `FOR UPDATE SKIP LOCKED`, executes providers, writes `ProviderRequests` and `BenchmarkResults`, then refreshes run counters.
4. The API broadcasts active-run snapshots through SignalR so the frontend can update progress views in near real time.
5. Reports are rendered directly from persisted run data and comparison calculations.

## Security

- Access and refresh tokens are split into separate cookies.
- API keys are encrypted at rest with AES-GCM.
- Custom endpoints are validated to avoid accidental local/private-network access unless explicitly enabled.
- All write flows are validated with FluentValidation.

## Persistence

- EF Core migrations live in `api/ModelForge.Api/Migrations`.
- The API applies migrations automatically on startup outside the `Testing` environment.
- The worker writes directly against the same schema using parameterized SQL.
