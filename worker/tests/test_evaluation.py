from evaluation import build_failure_evaluation, evaluate_response, round_cost
from models import JobContext, ProviderResponse


def make_job(**overrides: object) -> JobContext:
    payload = {
        "job_id": "job-1",
        "run_id": "run-1",
        "run_model_id": "run-model-1",
        "case_id": "case-1",
        "model_id": "model-1",
        "sequence_number": 0,
        "attempt_count": 1,
        "max_attempts": 3,
        "provider": "Mock",
        "model_name": "ModelForge Balanced",
        "display_name": "Balanced",
        "base_url": "mock://balanced",
        "encrypted_api_key": None,
        "system_prompt": "Return JSON.",
        "prompt": "Provide a summary and score.",
        "override_system_prompt": None,
        "expected_keywords": ["summary"],
        "forbidden_keywords": ["forbidden"],
        "expected_response_format": "json",
        "expected_json_fields": ["summary", "score"],
        "json_schema": "",
        "minimum_length": 10,
        "maximum_length": 500,
        "max_duration_ms": 5000,
        "expected_classification": None,
        "expected_code_elements": [],
        "temperature": 0.4,
        "top_p": 1.0,
        "max_tokens": 256,
        "seed": 7,
        "use_streaming": False,
        "stop_sequences": [],
        "input_token_price_per_1k": 0.001,
        "output_token_price_per_1k": 0.002,
        "cancellation_requested": False,
        "created_at": "2026-01-01T00:00:00+00:00",
    }
    payload.update(overrides)
    return JobContext(**payload)


def test_evaluate_response_rewards_valid_json_fields() -> None:
    job = make_job()
    response = ProviderResponse(
        success=True,
        response_text='{"summary":"ok","score":92}',
        response_format="json",
        duration_ms=900,
        ttft_ms=220,
        input_tokens=24,
        output_tokens=18,
        total_tokens=42,
        tokens_per_second=20.0,
        tokens_estimated=True,
        http_status_code=200,
    )

    result = evaluate_response(job, response)

    assert result.quality_score > 60
    assert any(detail.rule_name == "valid_json" and detail.passed for detail in result.details)
    assert any(detail.rule_name == "json_field:summary" and detail.passed for detail in result.details)
    assert any(detail.rule_name == "json_field:score" and detail.passed for detail in result.details)


def test_build_failure_evaluation_marks_provider_failure() -> None:
    job = make_job()
    response = ProviderResponse(
        success=False,
        response_text="",
        response_format="text",
        duration_ms=job.max_duration_ms,
        ttft_ms=job.max_duration_ms // 4,
        input_tokens=0,
        output_tokens=0,
        total_tokens=0,
        tokens_per_second=0.0,
        tokens_estimated=True,
        http_status_code=502,
        error_message="Upstream failed",
    )

    result = build_failure_evaluation(job, response)

    assert result.quality_score == 0.0
    assert result.details[0].rule_name == "provider_success"
    assert result.details[0].passed is False


def test_round_cost_uses_both_token_prices() -> None:
    assert round_cost(0.5, 1.25, 400, 200) == 0.45
