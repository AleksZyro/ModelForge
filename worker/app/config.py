from __future__ import annotations

import os
import socket
from dataclasses import dataclass


def _bool_env(name: str, default: bool) -> bool:
    raw = os.getenv(name)
    if raw is None:
        return default
    return raw.strip().lower() in {"1", "true", "yes", "on"}


@dataclass(frozen=True)
class Settings:
    database_url: str
    encryption_key: str
    poll_interval_seconds: float
    concurrency: int
    max_benchmark_retries: int
    worker_id: str
    enable_local_providers: bool


def load_settings() -> Settings:
    encryption_key = os.getenv("ENCRYPTION_KEY", "0123456789abcdef0123456789abcdef")
    environment = os.getenv("ASPNETCORE_ENVIRONMENT", "Production").lower()
    if environment not in {"development", "testing"} and encryption_key.strip() in {
        "",
        "change-me",
        "change-me-with-a-very-long-secret-value",
        "change-me-with-a-long-random-secret-for-production",
        "0123456789abcdef0123456789abcdef",
    }:
        raise ValueError("Set ENCRYPTION_KEY to the private encryption key shared with the API.")

    return Settings(
        database_url=os.getenv(
            "DATABASE_CONNECTION_STRING",
            "postgresql://modelforge:modelforge@localhost:5432/modelforge",
        ),
        encryption_key=encryption_key,
        poll_interval_seconds=float(os.getenv("WORKER_POLL_INTERVAL", "2")),
        concurrency=max(1, int(os.getenv("WORKER_CONCURRENCY", "2"))),
        max_benchmark_retries=max(1, int(os.getenv("MAX_BENCHMARK_RETRIES", "3"))),
        worker_id=os.getenv("WORKER_ID", socket.gethostname()),
        enable_local_providers=_bool_env("ENABLE_LOCAL_PROVIDERS", True),
    )
