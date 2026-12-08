# Deployment

## Docker Compose

The repository ships with a four-service `docker compose` setup:

- `postgres`
- `api`
- `worker`
- `frontend`

Start everything:

```bash
docker compose up --build
```

Stop and remove containers:

```bash
docker compose down
```

Reset the database volume:

```bash
docker compose down -v
```

## Production notes

- Set `ASPNETCORE_ENVIRONMENT=Production` in the Compose environment for both the API and worker. The local quickstart defaults to `Development`.
- Generate separate private values for `JWT_SECRET` (at least 32 UTF-8 bytes) and `ENCRYPTION_KEY` (shared by API and worker), and replace the database credentials.
- Demo seeding defaults to off outside Development. Set `Application__SeedDemoData=true` to opt in or `false` to disable it in Development. On an existing installation, disabling seeding preserves existing data. Secure or remove any existing demo account and plan for re-encryption of stored provider credentials before changing the encryption key.
- Set `Application__FrontendUrl` to the real browser origin to keep CORS tight.
- Keep `ENABLE_LOCAL_PROVIDERS=false` in hosted environments unless private-network access is intentional.
- The API applies EF migrations automatically on startup, so the container expects a reachable PostgreSQL instance.
