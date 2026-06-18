from __future__ import annotations

from contextlib import asynccontextmanager

from fastapi import FastAPI

from config import load_settings
from service import BenchmarkWorker

settings = load_settings()
worker = BenchmarkWorker(settings)


@asynccontextmanager
async def lifespan(app: FastAPI):
    await worker.start()
    try:
        yield
    finally:
        await worker.stop()


app = FastAPI(title="ModelForge Worker", version="1.0.0", lifespan=lifespan)


@app.get("/health")
async def health() -> dict[str, object]:
    summary = await worker.health_summary()
    summary["status"] = "healthy"
    return summary


@app.get("/health/ready")
async def ready() -> dict[str, object]:
    summary = await worker.health_summary()
    summary["status"] = "ready"
    return summary
