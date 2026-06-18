from __future__ import annotations

from dataclasses import dataclass
from typing import Any


@dataclass(slots=True)
class JobContext:
    job_id: str
    run_id: str
    run_model_id: str
    case_id: str
    model_id: str
    sequence_number: int
    attempt_count: int
    max_attempts: int
    provider: str
    model_name: str
    display_name: str
    base_url: str
    encrypted_api_key: str | None
    system_prompt: str
    prompt: str
    override_system_prompt: str | None
    expected_keywords: list[str]
    forbidden_keywords: list[str]
    expected_response_format: str
    expected_json_fields: list[str]
    json_schema: str
    minimum_length: int | None
    maximum_length: int | None
    max_duration_ms: int
    expected_classification: str | None
    expected_code_elements: list[str]
    temperature: float
    top_p: float
    max_tokens: int
    seed: int | None
    use_streaming: bool
    stop_sequences: list[str]
    input_token_price_per_1k: float | None
    output_token_price_per_1k: float | None
    cancellation_requested: bool
    created_at: str


@dataclass(slots=True)
class ProviderResponse:
    success: bool
    response_text: str
    response_format: str
    duration_ms: int
    ttft_ms: int
    input_tokens: int
    output_tokens: int
    total_tokens: int
    tokens_per_second: float
    tokens_estimated: bool
    http_status_code: int
    error_message: str | None = None
    raw_request: dict[str, Any] | None = None
    raw_response: str | None = None


@dataclass(slots=True)
class EvaluationDetail:
    rule_name: str
    passed: bool
    points_awarded: float
    points_deducted: float
    message: str
    metadata_json: str = "{}"


@dataclass(slots=True)
class EvaluationResult:
    quality_score: float
    speed_score: float
    stability_score: float
    overall_score: float
    details: list[EvaluationDetail]
