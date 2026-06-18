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

- Replace `JWT_SECRET`, `ENCRYPTION_KEY`, and database credentials with real secrets.
- Set `Application__FrontendUrl` to the real browser origin to keep CORS tight.
- Keep `ENABLE_LOCAL_PROVIDERS=false` in hosted environments unless private-network access is intentional.
- The API applies EF migrations automatically on startup, so the container expects a reachable PostgreSQL instance.
