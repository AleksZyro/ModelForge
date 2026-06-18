import base64
import hashlib

from cryptography.hazmat.primitives.ciphers.aead import AESGCM

from models import JobContext
from providers import ProviderGateway, decrypt_secret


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
        "system_prompt": "Be concise.",
        "prompt": "Explain local benchmarks.",
        "override_system_prompt": None,
        "expected_keywords": ["benchmarks"],
        "forbidden_keywords": [],
        "expected_response_format": "text",
        "expected_json_fields": [],
        "json_schema": "",
        "minimum_length": 5,
        "maximum_length": 2000,
        "max_duration_ms": 5000,
        "expected_classification": None,
        "expected_code_elements": [],
        "temperature": 0.4,
        "top_p": 1.0,
        "max_tokens": 256,
        "seed": 11,
        "use_streaming": False,
        "stop_sequences": [],
        "input_token_price_per_1k": None,
        "output_token_price_per_1k": None,
        "cancellation_requested": False,
        "created_at": "2026-01-01T00:00:00+00:00",
    }
    payload.update(overrides)
    return JobContext(**payload)


def encrypt_secret(plaintext: str, key: str) -> str:
    normalized_key = key.encode("utf-8") if len(key.encode("utf-8")) == 32 else hashlib.sha256(key.encode("utf-8")).digest()
    nonce = b"0123456789ab"
    aes = AESGCM(normalized_key)
    encrypted = aes.encrypt(nonce, plaintext.encode("utf-8"), None)
    cipher = encrypted[:-16]
    tag = encrypted[-16:]
    return base64.b64encode(nonce + tag + cipher).decode("utf-8")


def test_decrypt_secret_round_trip() -> None:
    key = "0123456789abcdef0123456789abcdef"
    ciphertext = encrypt_secret("sk-demo-key", key)

    assert decrypt_secret(ciphertext, key) == "sk-demo-key"


def test_mock_provider_is_deterministic() -> None:
    gateway = ProviderGateway("0123456789abcdef0123456789abcdef", True)
    job = make_job()

    first = gateway._complete_mock(job)
    second = gateway._complete_mock(job)

    assert first.response_text == second.response_text
    assert first.duration_ms == second.duration_ms
    assert first.http_status_code == 200
