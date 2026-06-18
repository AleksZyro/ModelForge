from __future__ import annotations

import asyncio
import json
import uuid
from datetime import datetime, timezone
from typing import Any

import psycopg
from psycopg.rows import dict_row

from config import Settings
from evaluation import round_cost
from models import EvaluationResult, JobContext, ProviderResponse


class WorkerRepository:
    def __init__(self, settings: Settings) -> None:
        self._settings = settings

    async def claim_job(self) -> dict[str, Any] | None:
        query = """
            WITH candidate AS (
                SELECT "Id"
                FROM "BenchmarkJobs"
                WHERE "Status" IN ('Queued', 'Retrying')
                  AND "AvailableAt" <= NOW()
                ORDER BY "AvailableAt", "CreatedAt"
                LIMIT 1
                FOR UPDATE SKIP LOCKED
            )
            UPDATE "BenchmarkJobs" AS job
            SET "Status" = 'Claimed',
                "ClaimedAt" = NOW(),
                "AttemptCount" = "AttemptCount" + 1,
                "WorkerId" = %(worker_id)s,
                "LastHeartbeatAt" = NOW(),
                "UpdatedAt" = NOW(),
                "ConcurrencyToken" = %(token)s
            FROM candidate
            WHERE job."Id" = candidate."Id"
            RETURNING job."Id", job."BenchmarkRunId";
        """
        async with await psycopg.AsyncConnection.connect(self._settings.database_url, row_factory=dict_row) as connection:
            async with connection.transaction():
                cursor = await connection.execute(
                    query,
                    {"worker_id": self._settings.worker_id, "token": uuid.uuid4().hex},
                )
                row = await cursor.fetchone()
                if row:
                    await connection.execute(
                        """
                        UPDATE "BenchmarkRuns"
                        SET "Status" = 'Running',
                            "StartedAt" = COALESCE("StartedAt", NOW()),
                            "LastActivityAt" = NOW(),
                            "UpdatedAt" = NOW(),
                            "ConcurrencyToken" = %(token)s
                        WHERE "Id" = %(run_id)s AND "Status" = 'Queued'
                        """,
                        {"run_id": row["BenchmarkRunId"], "token": uuid.uuid4().hex},
                    )
                return row

    async def load_job_context(self, job_id: str) -> JobContext:
        query = """
            SELECT
                job."Id" AS job_id,
                job."BenchmarkRunId" AS run_id,
                job."BenchmarkRunModelId" AS run_model_id,
                job."BenchmarkCaseId" AS case_id,
                model."Id" AS model_id,
                job."SequenceNumber" AS sequence_number,
                job."AttemptCount" AS attempt_count,
                job."MaxAttempts" AS max_attempts,
                run_model."Provider" AS provider,
                run_model."ModelName" AS model_name,
                run_model."SnapshotDisplayName" AS display_name,
                model."BaseUrl" AS base_url,
                secret."EncryptedApiKey" AS encrypted_api_key,
                benchmark_case."SystemPrompt" AS system_prompt,
                benchmark_case."UserPrompt" AS prompt,
                run."OverrideSystemPrompt" AS override_system_prompt,
                benchmark_case."ExpectedKeywordsJson" AS expected_keywords_json,
                benchmark_case."ForbiddenKeywordsJson" AS forbidden_keywords_json,
                benchmark_case."ExpectedResponseFormat" AS expected_response_format,
                benchmark_case."ExpectedJsonFieldsJson" AS expected_json_fields_json,
                benchmark_case."JsonSchema" AS json_schema,
                benchmark_case."MinimumLength" AS minimum_length,
                benchmark_case."MaximumLength" AS maximum_length,
                benchmark_case."MaxDurationMs" AS max_duration_ms,
                benchmark_case."ExpectedClassification" AS expected_classification,
                benchmark_case."ExpectedCodeElementsJson" AS expected_code_elements_json,
                run."Temperature" AS temperature,
                run."TopP" AS top_p,
                run."MaxTokens" AS max_tokens,
                run."Seed" AS seed,
                run."UseStreaming" AS use_streaming,
                run."StopSequencesJson" AS stop_sequences_json,
                run_model."InputTokenPricePer1k" AS input_token_price_per_1k,
                run_model."OutputTokenPricePer1k" AS output_token_price_per_1k,
                run."CancellationRequested" AS cancellation_requested,
                job."CreatedAt" AS created_at
            FROM "BenchmarkJobs" AS job
            JOIN "BenchmarkRuns" AS run ON run."Id" = job."BenchmarkRunId"
            JOIN "BenchmarkRunModels" AS run_model ON run_model."Id" = job."BenchmarkRunModelId"
            JOIN "ModelEndpoints" AS model ON model."Id" = run_model."ModelEndpointId"
            LEFT JOIN "ModelEndpointSecrets" AS secret ON secret."ModelEndpointId" = model."Id"
            JOIN "BenchmarkCases" AS benchmark_case ON benchmark_case."Id" = job."BenchmarkCaseId"
            WHERE job."Id" = %(job_id)s
        """
        async with await psycopg.AsyncConnection.connect(self._settings.database_url, row_factory=dict_row) as connection:
            cursor = await connection.execute(query, {"job_id": job_id})
            row = await cursor.fetchone()
        if row is None:
            raise RuntimeError(f"Job {job_id} not found")
        return JobContext(
            job_id=str(row["job_id"]),
            run_id=str(row["run_id"]),
            run_model_id=str(row["run_model_id"]),
            case_id=str(row["case_id"]),
            model_id=str(row["model_id"]),
            sequence_number=row["sequence_number"],
            attempt_count=row["attempt_count"],
            max_attempts=row["max_attempts"],
            provider=row["provider"],
            model_name=row["model_name"],
            display_name=row["display_name"],
            base_url=row["base_url"],
            encrypted_api_key=row["encrypted_api_key"],
            system_prompt=row["system_prompt"],
            prompt=row["prompt"],
            override_system_prompt=row["override_system_prompt"],
            expected_keywords=json.loads(row["expected_keywords_json"] or "[]"),
            forbidden_keywords=json.loads(row["forbidden_keywords_json"] or "[]"),
            expected_response_format=row["expected_response_format"],
            expected_json_fields=json.loads(row["expected_json_fields_json"] or "[]"),
            json_schema=row["json_schema"] or "",
            minimum_length=row["minimum_length"],
            maximum_length=row["maximum_length"],
            max_duration_ms=row["max_duration_ms"],
            expected_classification=row["expected_classification"],
            expected_code_elements=json.loads(row["expected_code_elements_json"] or "[]"),
            temperature=float(row["temperature"]),
            top_p=float(row["top_p"]),
            max_tokens=row["max_tokens"],
            seed=row["seed"],
            use_streaming=row["use_streaming"],
            stop_sequences=json.loads(row["stop_sequences_json"] or "[]"),
            input_token_price_per_1k=float(row["input_token_price_per_1k"]) if row["input_token_price_per_1k"] is not None else None,
            output_token_price_per_1k=float(row["output_token_price_per_1k"]) if row["output_token_price_per_1k"] is not None else None,
            cancellation_requested=row["cancellation_requested"],
            created_at=str(row["created_at"]),
        )

    async def mark_running(self, job_id: str) -> None:
        await self._execute(
            """
            UPDATE "BenchmarkJobs"
            SET "Status" = 'Running',
                "StartedAt" = COALESCE("StartedAt", NOW()),
                "LastHeartbeatAt" = NOW(),
                "UpdatedAt" = NOW(),
                "ConcurrencyToken" = %(token)s
            WHERE "Id" = %(job_id)s
            """,
            {"job_id": job_id, "token": uuid.uuid4().hex},
        )

    async def record_success(self, job: JobContext, provider_response: ProviderResponse, evaluation: EvaluationResult) -> None:
        provider_request_id = uuid.uuid4()
        result_id = uuid.uuid4()
        cost = round_cost(
            job.input_token_price_per_1k,
            job.output_token_price_per_1k,
            provider_response.input_tokens,
            provider_response.output_tokens,
        )
        async with await psycopg.AsyncConnection.connect(self._settings.database_url, row_factory=dict_row) as connection:
            async with connection.transaction():
                await connection.execute(
                    """
                    INSERT INTO "ProviderRequests" (
                        "Id", "BenchmarkRunId", "BenchmarkJobId", "ModelEndpointId", "Provider",
                        "EndpointUrl", "RequestBodyRedacted", "ResponseBodySnippet", "StatusCode",
                        "ErrorMessage", "DurationMs", "CreatedAt", "UpdatedAt", "ConcurrencyToken"
                    ) VALUES (
                        %(id)s, %(run_id)s, %(job_id)s, %(model_id)s, %(provider)s,
                        %(endpoint_url)s, %(request_body)s, %(response_body)s, %(status_code)s,
                        %(error_message)s, %(duration_ms)s, NOW(), NOW(), %(token)s
                    )
                    """,
                    {
                        "id": provider_request_id,
                        "run_id": job.run_id,
                        "job_id": job.job_id,
                        "model_id": job.model_id,
                        "provider": job.provider,
                        "endpoint_url": job.base_url,
                        "request_body": json.dumps(provider_response.raw_request or {}),
                        "response_body": (provider_response.raw_response or provider_response.response_text)[:4000],
                        "status_code": provider_response.http_status_code,
                        "error_message": provider_response.error_message,
                        "duration_ms": provider_response.duration_ms,
                        "token": uuid.uuid4().hex,
                    },
                )
                await connection.execute(
                    """
                    INSERT INTO "BenchmarkResults" (
                        "Id", "BenchmarkJobId", "BenchmarkRunId", "BenchmarkRunModelId", "BenchmarkCaseId",
                        "ProviderRequestId", "StartedAt", "EndedAt", "DurationMs", "TimeToFirstTokenMs",
                        "InputTokens", "OutputTokens", "TotalTokens", "TokensPerSecond", "TokensEstimated",
                        "HttpStatusCode", "Provider", "ModelName", "ParametersJson", "ResponseText",
                        "ResponseFormat", "ErrorMessage", "AttemptCount", "IsSuccess", "QualityScore",
                        "SpeedScore", "StabilityScore", "OverallScore", "Cost", "CreatedAt", "UpdatedAt", "ConcurrencyToken"
                    ) VALUES (
                        %(id)s, %(job_id)s, %(run_id)s, %(run_model_id)s, %(case_id)s,
                        %(provider_request_id)s, NOW() - (%(duration_ms)s || ' milliseconds')::interval, NOW(), %(duration_ms)s, %(ttft_ms)s,
                        %(input_tokens)s, %(output_tokens)s, %(total_tokens)s, %(tokens_per_second)s, %(tokens_estimated)s,
                        %(status_code)s, %(provider)s, %(model_name)s, %(parameters_json)s, %(response_text)s,
                        %(response_format)s, %(error_message)s, %(attempt_count)s, TRUE, %(quality_score)s,
                        %(speed_score)s, %(stability_score)s, %(overall_score)s, %(cost)s, NOW(), NOW(), %(token)s
                    )
                    """,
                    {
                        "id": result_id,
                        "job_id": job.job_id,
                        "run_id": job.run_id,
                        "run_model_id": job.run_model_id,
                        "case_id": job.case_id,
                        "provider_request_id": provider_request_id,
                        "duration_ms": provider_response.duration_ms,
                        "ttft_ms": provider_response.ttft_ms,
                        "input_tokens": provider_response.input_tokens,
                        "output_tokens": provider_response.output_tokens,
                        "total_tokens": provider_response.total_tokens,
                        "tokens_per_second": provider_response.tokens_per_second,
                        "tokens_estimated": provider_response.tokens_estimated,
                        "status_code": provider_response.http_status_code,
                        "provider": job.provider,
                        "model_name": job.model_name,
                        "parameters_json": json.dumps(
                            {
                                "temperature": job.temperature,
                                "topP": job.top_p,
                                "maxTokens": job.max_tokens,
                                "stream": job.use_streaming,
                            }
                        ),
                        "response_text": provider_response.response_text,
                        "response_format": provider_response.response_format,
                        "error_message": provider_response.error_message,
                        "attempt_count": job.attempt_count,
                        "quality_score": evaluation.quality_score,
                        "speed_score": evaluation.speed_score,
                        "stability_score": evaluation.stability_score,
                        "overall_score": evaluation.overall_score,
                        "cost": cost,
                        "token": uuid.uuid4().hex,
                    },
                )
                for detail in evaluation.details:
                    await connection.execute(
                        """
                        INSERT INTO "EvaluationDetails" (
                            "Id", "BenchmarkResultId", "RuleName", "Passed", "PointsAwarded",
                            "PointsDeducted", "Message", "MetadataJson", "CreatedAt", "UpdatedAt", "ConcurrencyToken"
                        ) VALUES (
                            %(id)s, %(result_id)s, %(rule_name)s, %(passed)s, %(points_awarded)s,
                            %(points_deducted)s, %(message)s, %(metadata_json)s, NOW(), NOW(), %(token)s
                        )
                        """,
                        {
                            "id": uuid.uuid4(),
                            "result_id": result_id,
                            "rule_name": detail.rule_name,
                            "passed": detail.passed,
                            "points_awarded": detail.points_awarded,
                            "points_deducted": detail.points_deducted,
                            "message": detail.message,
                            "metadata_json": detail.metadata_json,
                            "token": uuid.uuid4().hex,
                        },
                    )
                await connection.execute(
                    """
                    UPDATE "BenchmarkJobs"
                    SET "Status" = 'Completed',
                        "CompletedAt" = NOW(),
                        "LastHeartbeatAt" = NOW(),
                        "UpdatedAt" = NOW(),
                        "ConcurrencyToken" = %(token)s
                    WHERE "Id" = %(job_id)s
                    """,
                    {"job_id": job.job_id, "token": uuid.uuid4().hex},
                )
                await self._refresh_run(connection, job.run_id)

    async def record_retry(self, job: JobContext, error_message: str, backoff_seconds: int) -> None:
        await self._execute(
            """
            UPDATE "BenchmarkJobs"
            SET "Status" = 'Retrying',
                "AvailableAt" = NOW() + (%(backoff_seconds)s || ' seconds')::interval,
                "ErrorType" = 'temporary',
                "ErrorMessage" = %(error_message)s,
                "UpdatedAt" = NOW(),
                "ConcurrencyToken" = %(token)s
            WHERE "Id" = %(job_id)s
            """,
            {
                "job_id": job.job_id,
                "backoff_seconds": backoff_seconds,
                "error_message": error_message[:1200],
                "token": uuid.uuid4().hex,
            },
        )

    async def record_failure(self, job: JobContext, provider_response: ProviderResponse, evaluation: EvaluationResult) -> None:
        provider_request_id = uuid.uuid4()
        result_id = uuid.uuid4()
        async with await psycopg.AsyncConnection.connect(self._settings.database_url, row_factory=dict_row) as connection:
            async with connection.transaction():
                await connection.execute(
                    """
                    INSERT INTO "ProviderRequests" (
                        "Id", "BenchmarkRunId", "BenchmarkJobId", "ModelEndpointId", "Provider",
                        "EndpointUrl", "RequestBodyRedacted", "ResponseBodySnippet", "StatusCode",
                        "ErrorMessage", "DurationMs", "CreatedAt", "UpdatedAt", "ConcurrencyToken"
                    ) VALUES (
                        %(id)s, %(run_id)s, %(job_id)s, %(model_id)s, %(provider)s,
                        %(endpoint_url)s, %(request_body)s, %(response_body)s, %(status_code)s,
                        %(error_message)s, %(duration_ms)s, NOW(), NOW(), %(token)s
                    )
                    """,
                    {
                        "id": provider_request_id,
                        "run_id": job.run_id,
                        "job_id": job.job_id,
                        "model_id": job.model_id,
                        "provider": job.provider,
                        "endpoint_url": job.base_url,
                        "request_body": json.dumps(provider_response.raw_request or {}),
                        "response_body": (provider_response.raw_response or "")[:4000],
                        "status_code": provider_response.http_status_code,
                        "error_message": (provider_response.error_message or "")[:1200],
                        "duration_ms": provider_response.duration_ms,
                        "token": uuid.uuid4().hex,
                    },
                )
                await connection.execute(
                    """
                    INSERT INTO "BenchmarkResults" (
                        "Id", "BenchmarkJobId", "BenchmarkRunId", "BenchmarkRunModelId", "BenchmarkCaseId",
                        "ProviderRequestId", "StartedAt", "EndedAt", "DurationMs", "TimeToFirstTokenMs",
                        "InputTokens", "OutputTokens", "TotalTokens", "TokensPerSecond", "TokensEstimated",
                        "HttpStatusCode", "Provider", "ModelName", "ParametersJson", "ResponseText",
                        "ResponseFormat", "ErrorMessage", "AttemptCount", "IsSuccess", "QualityScore",
                        "SpeedScore", "StabilityScore", "OverallScore", "Cost", "CreatedAt", "UpdatedAt", "ConcurrencyToken"
                    ) VALUES (
                        %(id)s, %(job_id)s, %(run_id)s, %(run_model_id)s, %(case_id)s,
                        %(provider_request_id)s, NOW() - (%(duration_ms)s || ' milliseconds')::interval, NOW(), %(duration_ms)s, %(ttft_ms)s,
                        %(input_tokens)s, %(output_tokens)s, %(total_tokens)s, %(tokens_per_second)s, TRUE,
                        %(status_code)s, %(provider)s, %(model_name)s, %(parameters_json)s, '', 'text',
                        %(error_message)s, %(attempt_count)s, FALSE, %(quality_score)s, %(speed_score)s, %(stability_score)s, %(overall_score)s, 0, NOW(), NOW(), %(token)s
                    )
                    """,
                    {
                        "id": result_id,
                        "job_id": job.job_id,
                        "run_id": job.run_id,
                        "run_model_id": job.run_model_id,
                        "case_id": job.case_id,
                        "provider_request_id": provider_request_id,
                        "duration_ms": provider_response.duration_ms,
                        "ttft_ms": provider_response.ttft_ms,
                        "input_tokens": provider_response.input_tokens,
                        "output_tokens": provider_response.output_tokens,
                        "total_tokens": provider_response.total_tokens,
                        "tokens_per_second": provider_response.tokens_per_second,
                        "status_code": provider_response.http_status_code,
                        "provider": job.provider,
                        "model_name": job.model_name,
                        "parameters_json": json.dumps({"temperature": job.temperature, "topP": job.top_p, "maxTokens": job.max_tokens}),
                        "error_message": provider_response.error_message or "Provider failure",
                        "attempt_count": job.attempt_count,
                        "quality_score": evaluation.quality_score,
                        "speed_score": evaluation.speed_score,
                        "stability_score": evaluation.stability_score,
                        "overall_score": evaluation.overall_score,
                        "token": uuid.uuid4().hex,
                    },
                )
                for detail in evaluation.details:
                    await connection.execute(
                        """
                        INSERT INTO "EvaluationDetails" (
                            "Id", "BenchmarkResultId", "RuleName", "Passed", "PointsAwarded",
                            "PointsDeducted", "Message", "MetadataJson", "CreatedAt", "UpdatedAt", "ConcurrencyToken"
                        ) VALUES (
                            %(id)s, %(result_id)s, %(rule_name)s, %(passed)s, %(points_awarded)s,
                            %(points_deducted)s, %(message)s, %(metadata_json)s, NOW(), NOW(), %(token)s
                        )
                        """,
                        {
                            "id": uuid.uuid4(),
                            "result_id": result_id,
                            "rule_name": detail.rule_name,
                            "passed": detail.passed,
                            "points_awarded": detail.points_awarded,
                            "points_deducted": detail.points_deducted,
                            "message": detail.message,
                            "metadata_json": detail.metadata_json,
                            "token": uuid.uuid4().hex,
                        },
                    )
                await connection.execute(
                    """
                    UPDATE "BenchmarkJobs"
                    SET "Status" = 'Failed',
                        "CompletedAt" = NOW(),
                        "ErrorType" = 'final',
                        "ErrorMessage" = %(error_message)s,
                        "LastHeartbeatAt" = NOW(),
                        "UpdatedAt" = NOW(),
                        "ConcurrencyToken" = %(token)s
                    WHERE "Id" = %(job_id)s
                    """,
                    {"job_id": job.job_id, "error_message": (provider_response.error_message or "")[:1200], "token": uuid.uuid4().hex},
                )
                await self._refresh_run(connection, job.run_id)

    async def mark_cancelled(self, job: JobContext) -> None:
        async with await psycopg.AsyncConnection.connect(self._settings.database_url, row_factory=dict_row) as connection:
            async with connection.transaction():
                await connection.execute(
                    """
                    UPDATE "BenchmarkJobs"
                    SET "Status" = 'Cancelled',
                        "CompletedAt" = NOW(),
                        "UpdatedAt" = NOW(),
                        "ConcurrencyToken" = %(token)s
                    WHERE "Id" = %(job_id)s
                    """,
                    {"job_id": job.job_id, "token": uuid.uuid4().hex},
                )
                await self._refresh_run(connection, job.run_id)

    async def cancel_requested_runs(self) -> None:
        async with await psycopg.AsyncConnection.connect(self._settings.database_url, row_factory=dict_row) as connection:
            async with connection.transaction():
                cursor = await connection.execute(
                    """
                    UPDATE "BenchmarkJobs" AS job
                    SET "Status" = 'Cancelled',
                        "CompletedAt" = NOW(),
                        "UpdatedAt" = NOW(),
                        "ConcurrencyToken" = %(token)s
                    FROM "BenchmarkRuns" AS run
                    WHERE run."Id" = job."BenchmarkRunId"
                      AND run."CancellationRequested" = TRUE
                      AND job."Status" IN ('Queued', 'Retrying')
                    RETURNING job."BenchmarkRunId";
                    """,
                    {"token": uuid.uuid4().hex},
                )
                rows = await cursor.fetchall()
                for run_id in {row["BenchmarkRunId"] for row in rows}:
                    await self._refresh_run(connection, run_id)

    async def touch_worker_heartbeat(self) -> None:
        async with await psycopg.AsyncConnection.connect(self._settings.database_url, row_factory=dict_row) as connection:
            async with connection.transaction():
                await connection.execute(
                    """
                    INSERT INTO "ApplicationSettings" ("Id", "Key", "Value", "Description", "CreatedAt", "UpdatedAt", "ConcurrencyToken")
                    VALUES (%(id)s, 'worker.lastHeartbeat', %(value)s, 'Last recorded worker heartbeat', NOW(), NOW(), %(token)s)
                    ON CONFLICT ("Key") DO UPDATE
                    SET "Value" = EXCLUDED."Value",
                        "UpdatedAt" = NOW(),
                        "ConcurrencyToken" = %(token)s
                    """,
                    {
                        "id": uuid.uuid4(),
                        "value": datetime.now(timezone.utc).isoformat(),
                        "token": uuid.uuid4().hex,
                    },
                )

    async def get_health_summary(self) -> dict[str, Any]:
        async with await psycopg.AsyncConnection.connect(self._settings.database_url, row_factory=dict_row) as connection:
            queued_cursor = await connection.execute("""SELECT COUNT(*) AS count FROM "BenchmarkJobs" WHERE "Status" = 'Queued'""")
            running_cursor = await connection.execute("""SELECT COUNT(*) AS count FROM "BenchmarkJobs" WHERE "Status" IN ('Claimed', 'Running')""")
            queued = (await queued_cursor.fetchone())["count"]
            running = (await running_cursor.fetchone())["count"]
        return {"queuedJobs": queued, "runningJobs": running, "workerId": self._settings.worker_id}

    async def _execute(self, query: str, params: dict[str, Any]) -> None:
        async with await psycopg.AsyncConnection.connect(self._settings.database_url, row_factory=dict_row) as connection:
            await connection.execute(query, params)
            await connection.commit()

    async def _refresh_run(self, connection: psycopg.AsyncConnection[Any], run_id: str) -> None:
        await connection.execute(
            """
            UPDATE "BenchmarkRuns" AS run
            SET
                "CompletedJobs" = counters.completed_jobs,
                "SuccessfulJobs" = counters.successful_jobs,
                "FailedJobs" = counters.failed_jobs,
                "LastActivityAt" = NOW(),
                "CompletedAt" = CASE WHEN counters.pending_jobs = 0 THEN NOW() ELSE run."CompletedAt" END,
                "Status" = CASE
                    WHEN run."CancellationRequested" = TRUE AND counters.pending_jobs = 0 THEN 'Cancelled'
                    WHEN counters.pending_jobs = 0 AND counters.failed_jobs > 0 AND counters.successful_jobs = 0 THEN 'Failed'
                    WHEN counters.pending_jobs = 0 THEN 'Completed'
                    ELSE 'Running'
                END,
                "UpdatedAt" = NOW(),
                "ConcurrencyToken" = %(token)s
            FROM (
                SELECT
                    COUNT(*) FILTER (WHERE "Status" IN ('Completed', 'Failed', 'Cancelled', 'TimedOut')) AS completed_jobs,
                    COUNT(*) FILTER (WHERE "Status" = 'Completed') AS successful_jobs,
                    COUNT(*) FILTER (WHERE "Status" IN ('Failed', 'TimedOut')) AS failed_jobs,
                    COUNT(*) FILTER (WHERE "Status" IN ('Queued', 'Claimed', 'Running', 'Retrying')) AS pending_jobs
                FROM "BenchmarkJobs"
                WHERE "BenchmarkRunId" = %(run_id)s
            ) AS counters
            WHERE run."Id" = %(run_id)s
            """,
            {"run_id": run_id, "token": uuid.uuid4().hex},
        )
