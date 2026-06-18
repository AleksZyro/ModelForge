from __future__ import annotations

import json
from typing import Iterable

from models import EvaluationDetail, EvaluationResult, JobContext, ProviderResponse


def estimate_tokens(text: str) -> int:
    words = len([part for part in text.split() if part.strip()])
    return max(16, int(round(words * 1.35)))


def evaluate_response(job: JobContext, provider_response: ProviderResponse) -> EvaluationResult:
    response_text = provider_response.response_text or ""
    lower_response = response_text.lower()
    details: list[EvaluationDetail] = []

    details.append(
        EvaluationDetail(
            rule_name="response_not_empty",
            passed=bool(response_text.strip()),
            points_awarded=18.0 if response_text.strip() else 0.0,
            points_deducted=0.0 if response_text.strip() else 18.0,
            message="Response contains content." if response_text.strip() else "Response is empty.",
        )
    )

    for keyword in job.expected_keywords:
        passed = keyword.lower() in lower_response
        details.append(
            EvaluationDetail(
                rule_name=f"keyword:{keyword}",
                passed=passed,
                points_awarded=8.0 if passed else 0.0,
                points_deducted=0.0 if passed else 8.0,
                message=f"Expected keyword '{keyword}' {'found' if passed else 'missing'}.",
            )
        )

    for keyword in job.forbidden_keywords:
        passed = keyword.lower() not in lower_response
        details.append(
            EvaluationDetail(
                rule_name=f"forbidden:{keyword}",
                passed=passed,
                points_awarded=5.0 if passed else 0.0,
                points_deducted=0.0 if passed else 5.0,
                message=f"Forbidden keyword '{keyword}' {'absent' if passed else 'detected'}.",
            )
        )

    json_document = None
    if job.expected_response_format == "json":
        try:
            json_document = json.loads(response_text)
            details.append(
                EvaluationDetail(
                    rule_name="valid_json",
                    passed=True,
                    points_awarded=18.0,
                    points_deducted=0.0,
                    message="Response is valid JSON.",
                )
            )
        except json.JSONDecodeError:
            details.append(
                EvaluationDetail(
                    rule_name="valid_json",
                    passed=False,
                    points_awarded=0.0,
                    points_deducted=18.0,
                    message="Response is not valid JSON.",
                )
            )

        if isinstance(json_document, dict):
            for field in job.expected_json_fields:
                passed = field in json_document
                details.append(
                    EvaluationDetail(
                        rule_name=f"json_field:{field}",
                        passed=passed,
                        points_awarded=6.0 if passed else 0.0,
                        points_deducted=0.0 if passed else 6.0,
                        message=f"Field '{field}' {'present' if passed else 'missing'}.",
                    )
                )

    for code_element in job.expected_code_elements:
        passed = code_element.lower() in lower_response
        details.append(
            EvaluationDetail(
                rule_name=f"code:{code_element}",
                passed=passed,
                points_awarded=5.0 if passed else 0.0,
                points_deducted=0.0 if passed else 5.0,
                message=f"Code element '{code_element}' {'found' if passed else 'missing'}.",
            )
        )

    within_length = len(response_text) >= (job.minimum_length or 0) and len(response_text) <= (job.maximum_length or 10_000_000)
    details.append(
        EvaluationDetail(
            rule_name="length_range",
            passed=within_length,
            points_awarded=8.0 if within_length else 0.0,
            points_deducted=0.0 if within_length else 8.0,
            message="Response length is within range." if within_length else "Response length is outside the configured range.",
        )
    )

    within_duration = provider_response.duration_ms <= job.max_duration_ms
    details.append(
        EvaluationDetail(
            rule_name="duration_limit",
            passed=within_duration,
            points_awarded=12.0 if within_duration else 0.0,
            points_deducted=0.0 if within_duration else 12.0,
            message="Execution completed within the allowed duration." if within_duration else "Execution exceeded the allowed duration.",
        )
    )

    if job.expected_classification:
        passed = job.expected_classification.lower() in lower_response
        details.append(
            EvaluationDetail(
                rule_name="classification_match",
                passed=passed,
                points_awarded=10.0 if passed else 0.0,
                points_deducted=0.0 if passed else 10.0,
                message="Expected class found." if passed else "Expected class not found.",
            )
        )

    details.append(
        EvaluationDetail(
            rule_name="provider_success",
            passed=provider_response.success,
            points_awarded=10.0 if provider_response.success else 0.0,
            points_deducted=0.0 if provider_response.success else 20.0,
            message="Provider call succeeded." if provider_response.success else "Provider call failed.",
        )
    )

    awarded = sum(detail.points_awarded for detail in details)
    deducted = sum(detail.points_deducted for detail in details)
    quality_score = max(0.0, min(100.0, awarded - deducted))
    duration_factor = provider_response.duration_ms / max(float(job.max_duration_ms), 1.0)
    speed_score = max(0.0, min(100.0, 100.0 - duration_factor * 45.0))
    stability_baseline = 88.0 if provider_response.success else 28.0
    if job.expected_response_format == "json" and json_document is None:
        stability_baseline -= 18.0
    stability_score = max(0.0, min(100.0, stability_baseline))
    overall_score = round(quality_score * 0.5 + speed_score * 0.2 + stability_score * 0.3, 2)

    return EvaluationResult(
        quality_score=round(quality_score, 2),
        speed_score=round(speed_score, 2),
        stability_score=round(stability_score, 2),
        overall_score=overall_score,
        details=details,
    )


def build_failure_evaluation(job: JobContext, provider_response: ProviderResponse) -> EvaluationResult:
    detail = EvaluationDetail(
        rule_name="provider_success",
        passed=False,
        points_awarded=0.0,
        points_deducted=20.0,
        message=provider_response.error_message or "Provider call failed.",
    )
    return EvaluationResult(
        quality_score=0.0,
        speed_score=max(0.0, min(100.0, 100.0 - provider_response.duration_ms / max(float(job.max_duration_ms), 1.0) * 45.0)),
        stability_score=18.0,
        overall_score=9.0,
        details=[detail],
    )


def round_cost(input_price_per_1k: float | None, output_price_per_1k: float | None, input_tokens: int, output_tokens: int) -> float:
    cost = ((input_price_per_1k or 0.0) * input_tokens + (output_price_per_1k or 0.0) * output_tokens) / 1000.0
    return round(cost, 4)
