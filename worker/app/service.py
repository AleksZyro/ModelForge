from __future__ import annotations

import asyncio
import logging
from contextlib import suppress

from config import Settings
from database import WorkerRepository
from evaluation import build_failure_evaluation, evaluate_response
from models import JobContext, ProviderResponse
from providers import ProviderError, ProviderGateway

logger = logging.getLogger("modelforge.worker")


class BenchmarkWorker:
    def __init__(self, settings: Settings) -> None:
        self._settings = settings
        self._repository = WorkerRepository(settings)
        self._provider_gateway = ProviderGateway(settings.encryption_key, settings.enable_local_providers)
        self._tasks: list[asyncio.Task[None]] = []
        self._heartbeat_task: asyncio.Task[None] | None = None
        self._stop_event = asyncio.Event()

    async def start(self) -> None:
        logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s %(message)s")
        self._heartbeat_task = asyncio.create_task(self._heartbeat_loop(), name="worker-heartbeat")
        for index in range(self._settings.concurrency):
            self._tasks.append(asyncio.create_task(self._run_loop(index), name=f"worker-loop-{index}"))

    async def stop(self) -> None:
        self._stop_event.set()
        for task in self._tasks:
            task.cancel()
        if self._heartbeat_task:
            self._heartbeat_task.cancel()

        for task in self._tasks:
            with suppress(asyncio.CancelledError):
                await task
        if self._heartbeat_task:
            with suppress(asyncio.CancelledError):
                await self._heartbeat_task

    async def health_summary(self) -> dict[str, object]:
        return await self._repository.get_health_summary()

    async def _run_loop(self, worker_index: int) -> None:
        while not self._stop_event.is_set():
            try:
                await self._repository.cancel_requested_runs()
                claimed = await self._repository.claim_job()
                if not claimed:
                    await asyncio.sleep(self._settings.poll_interval_seconds)
                    continue

                job = await self._repository.load_job_context(str(claimed["Id"]))
                if job.cancellation_requested:
                    await self._repository.mark_cancelled(job)
                    continue

                await self._repository.mark_running(job.job_id)
                logger.info("Processing job %s for run %s on worker %s", job.job_id, job.run_id, worker_index)
                await self._process_job(job)
            except asyncio.CancelledError:
                raise
            except Exception:  # noqa: BLE001
                logger.exception("Worker loop iteration failed")
                await asyncio.sleep(self._settings.poll_interval_seconds)

    async def _process_job(self, job: JobContext) -> None:
        try:
            provider_response = await self._provider_gateway.complete(job)
        except ProviderError as exc:
            provider_response = ProviderResponse(
                success=False,
                response_text="",
                response_format="text",
                duration_ms=job.max_duration_ms,
                ttft_ms=max(40, job.max_duration_ms // 4),
                input_tokens=0,
                output_tokens=0,
                total_tokens=0,
                tokens_per_second=0.0,
                tokens_estimated=True,
                http_status_code=exc.status_code or 502,
                error_message=str(exc),
                raw_request={"prompt": job.prompt},
                raw_response="",
            )
            if exc.retryable and job.attempt_count < job.max_attempts:
                backoff_seconds = min(60, 2 ** max(job.attempt_count - 1, 0))
                await self._repository.record_retry(job, str(exc), backoff_seconds)
                return

            evaluation = build_failure_evaluation(job, provider_response)
            await self._repository.record_failure(job, provider_response, evaluation)
            return

        evaluation = evaluate_response(job, provider_response)
        await self._repository.record_success(job, provider_response, evaluation)

    async def _heartbeat_loop(self) -> None:
        while not self._stop_event.is_set():
            try:
                await self._repository.touch_worker_heartbeat()
            except asyncio.CancelledError:
                raise
            except Exception:  # noqa: BLE001
                logger.exception("Failed to update worker heartbeat")
            await asyncio.sleep(max(5.0, self._settings.poll_interval_seconds))
