from __future__ import annotations

import base64
import hashlib
import json
import random
import time
from dataclasses import dataclass
from typing import Any

import httpx
from cryptography.hazmat.primitives.ciphers.aead import AESGCM

from evaluation import estimate_tokens
from models import JobContext, ProviderResponse


class ProviderError(Exception):
    def __init__(self, message: str, retryable: bool, status_code: int = 0) -> None:
        super().__init__(message)
        self.retryable = retryable
        self.status_code = status_code


@dataclass(frozen=True)
class MockProfile:
    base_latency_ms: int
    base_ttft_ms: int
    quality: float
    stability: float
    failure_rate: float
    invalid_json_rate: float


MOCK_PROFILES: dict[str, MockProfile] = {
    "ModelForge Swift": MockProfile(430, 110, 0.69, 0.88, 0.03, 0.02),
    "ModelForge Balanced": MockProfile(820, 220, 0.85, 0.97, 0.01, 0.01),
    "ModelForge Accurate": MockProfile(1680, 520, 0.95, 0.94, 0.005, 0.005),
    "ModelForge Experimental": MockProfile(1180, 330, 0.74, 0.62, 0.16, 0.22),
}


def decrypt_secret(ciphertext: str, key: str) -> str:
    raw = key.strip().encode("utf-8")
    normalized_key = raw if len(raw) == 32 else hashlib.sha256(raw).digest()
    payload = base64.b64decode(ciphertext)
    nonce = payload[:12]
    tag = payload[12:28]
    cipher = payload[28:]
    aesgcm = AESGCM(normalized_key)
    plaintext = aesgcm.decrypt(nonce, cipher + tag, None)
    return plaintext.decode("utf-8")


class ProviderGateway:
    def __init__(self, encryption_key: str, enable_local_providers: bool) -> None:
        self._encryption_key = encryption_key
        self._enable_local_providers = enable_local_providers

    async def complete(self, job: JobContext) -> ProviderResponse:
        provider = job.provider.lower()
        if provider == "mock":
            return self._complete_mock(job)

        api_key = decrypt_secret(job.encrypted_api_key, self._encryption_key) if job.encrypted_api_key else None
        if provider == "ollama":
            return await self._complete_ollama(job, api_key)
        if provider in {"lmstudio", "openaicompatible"}:
            return await self._complete_openai_compatible(job, api_key)
        if provider == "customhttp":
            return await self._complete_custom(job, api_key)

        raise ProviderError(f"Unsupported provider: {job.provider}", retryable=False)

    def _complete_mock(self, job: JobContext) -> ProviderResponse:
        profile = MOCK_PROFILES.get(job.model_name, MOCK_PROFILES["ModelForge Balanced"])
        seed = int.from_bytes(hashlib.sha256(f"{job.model_name}|{job.prompt}|{job.system_prompt}|{job.seed}".encode("utf-8")).digest()[:4], "big")
        rng = random.Random(seed)
        if rng.random() < profile.failure_rate:
            duration = profile.base_latency_ms + rng.randint(120, 420)
            return ProviderResponse(
                success=False,
                response_text="",
                response_format="text",
                duration_ms=duration,
                ttft_ms=profile.base_ttft_ms,
                input_tokens=estimate_tokens(job.prompt),
                output_tokens=0,
                total_tokens=estimate_tokens(job.prompt),
                tokens_per_second=0.0,
                tokens_estimated=True,
                http_status_code=502,
                error_message="Deterministic mock failure occurred.",
                raw_request={"prompt": job.prompt},
                raw_response="",
            )

        invalid_json = job.expected_response_format == "json" and rng.random() < profile.invalid_json_rate
        response_text = _build_mock_response(job, invalid_json, profile.quality)
        duration = profile.base_latency_ms + rng.randint(0, 260) + int((1.0 - profile.quality) * 880)
        output_tokens = estimate_tokens(response_text)
        total_tokens = estimate_tokens(job.prompt) + output_tokens
        return ProviderResponse(
            success=True,
            response_text=response_text,
            response_format="json" if response_text.strip().startswith("{") else "text",
            duration_ms=duration,
            ttft_ms=profile.base_ttft_ms + rng.randint(0, 90),
            input_tokens=estimate_tokens(job.prompt),
            output_tokens=output_tokens,
            total_tokens=total_tokens,
            tokens_per_second=round(output_tokens / max(duration / 1000.0, 0.001), 2),
            tokens_estimated=True,
            http_status_code=200,
            raw_request={"prompt": job.prompt, "systemPrompt": job.override_system_prompt or job.system_prompt},
            raw_response=response_text,
        )

    async def _complete_openai_compatible(self, job: JobContext, api_key: str | None) -> ProviderResponse:
        payload = {
            "model": job.model_name,
            "stream": False,
            "temperature": job.temperature,
            "top_p": job.top_p,
            "max_tokens": job.max_tokens,
            "messages": [
                {"role": "system", "content": job.override_system_prompt or job.system_prompt},
                {"role": "user", "content": job.prompt},
            ],
        }
        return await self._post_json(job, "v1/chat/completions", payload, api_key, parse_mode="openai")

    async def _complete_ollama(self, job: JobContext, api_key: str | None) -> ProviderResponse:
        payload = {
            "model": job.model_name,
            "prompt": job.prompt,
            "system": job.override_system_prompt or job.system_prompt,
            "stream": False,
            "options": {"temperature": job.temperature, "num_predict": job.max_tokens},
        }
        return await self._post_json(job, "api/generate", payload, api_key, parse_mode="ollama")

    async def _complete_custom(self, job: JobContext, api_key: str | None) -> ProviderResponse:
        payload = {
            "model": job.model_name,
            "systemPrompt": job.override_system_prompt or job.system_prompt,
            "prompt": job.prompt,
            "temperature": job.temperature,
            "topP": job.top_p,
            "maxTokens": job.max_tokens,
            "stream": False,
        }
        return await self._post_json(job, "", payload, api_key, parse_mode="custom")

    async def _post_json(self, job: JobContext, path: str, payload: dict[str, Any], api_key: str | None, parse_mode: str) -> ProviderResponse:
        headers: dict[str, str] = {}
        if api_key:
            headers["Authorization"] = f"Bearer {api_key}"

        timeout_seconds = max(5.0, job.max_duration_ms / 1000.0 + 5.0)
        started_at = time.perf_counter()
        try:
            async with httpx.AsyncClient(base_url=job.base_url.rstrip("/") + "/", timeout=timeout_seconds, headers=headers) as client:
                response = await client.post(path, json=payload)
        except httpx.TimeoutException as exc:
            raise ProviderError("Provider request timed out.", retryable=True) from exc
        except httpx.ConnectError as exc:
            raise ProviderError("Provider connection failed.", retryable=True) from exc

        duration_ms = int((time.perf_counter() - started_at) * 1000)
        text = response.text
        if response.status_code in {401, 403}:
            raise ProviderError("Provider authentication failed.", retryable=False, status_code=response.status_code)
        if response.status_code in {408, 409, 425, 429} or response.status_code >= 500:
            raise ProviderError("Provider request failed with a retryable status.", retryable=True, status_code=response.status_code)
        if response.status_code >= 400:
            raise ProviderError("Provider request failed.", retryable=False, status_code=response.status_code)

        output_text = text
        output_tokens = 0
        usage_available = False
        try:
            payload_json = response.json()
            if parse_mode == "openai":
                output_text = payload_json["choices"][0]["message"]["content"]
                usage = payload_json.get("usage") or {}
                if "completion_tokens" in usage:
                    output_tokens = int(usage["completion_tokens"])
                    usage_available = True
            elif parse_mode == "ollama":
                output_text = payload_json.get("response", "")
            elif parse_mode == "custom":
                output_text = payload_json.get("text", text)
        except (ValueError, KeyError, TypeError):
            output_text = text

        if output_tokens == 0:
            output_tokens = estimate_tokens(output_text)

        input_tokens = estimate_tokens(job.prompt)
        total_tokens = input_tokens + output_tokens
        return ProviderResponse(
            success=True,
            response_text=output_text,
            response_format="json" if output_text.strip().startswith("{") else "text",
            duration_ms=duration_ms,
            ttft_ms=max(40, duration_ms // 4),
            input_tokens=input_tokens,
            output_tokens=output_tokens,
            total_tokens=total_tokens,
            tokens_per_second=round(output_tokens / max(duration_ms / 1000.0, 0.001), 2),
            tokens_estimated=not usage_available,
            http_status_code=response.status_code,
            raw_request=payload,
            raw_response=text,
        )


def _build_mock_response(job: JobContext, invalid_json: bool, quality: float) -> str:
    if job.expected_response_format == "json":
        if invalid_json:
            return '{"summary":"partial","score":'
        payload: dict[str, Any] = {}
        for field in job.expected_json_fields:
            payload[field] = {
                "score": 92 if quality > 0.85 else 74,
                "confidence": 0.81,
                "enabled": True,
                "items": ["prepare images", "apply migrations", "run health checks"],
                "metrics": {"latencyMs": 820, "ttftMs": 210, "tokensPerSecond": 46.5},
            }.get(field, f"{field} generated by {job.model_name}")
        if not payload:
            payload["summary"] = f"Structured output from {job.model_name}"
        return json.dumps(payload)

    if job.expected_response_format == "code":
        return (
            "```ts\n"
            "export function formatLatency(milliseconds: number) {\n"
            "  return `${milliseconds} ms`;\n"
            "}\n"
            "```\n"
            "The function keeps the formatting deterministic and easy to test."
        )

    if job.expected_classification:
        return f"Classification: {job.expected_classification}\nReason: The input matches the expected benchmark tone."

    keyword_text = f" It explicitly references {', '.join(job.expected_keywords)}." if job.expected_keywords else ""
    quality_hint = (
        "The answer is detailed and precise."
        if quality > 0.9
        else "The answer is balanced and clear."
        if quality > 0.8
        else "The answer is concise and utilitarian."
    )
    return f"{quality_hint}{keyword_text} Generated by {job.model_name} for the prompt: {job.prompt}"
