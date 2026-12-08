import pytest

from config import load_settings


@pytest.mark.parametrize("environment", [None, "Production", "Staging"])
@pytest.mark.parametrize("key", [None, " ", " 0123456789abcdef0123456789abcdef "])
def test_deployed_worker_requires_private_key(monkeypatch, environment, key):
    monkeypatch.delenv("ASPNETCORE_ENVIRONMENT", raising=False)
    monkeypatch.delenv("ENCRYPTION_KEY", raising=False)
    if environment is not None:
        monkeypatch.setenv("ASPNETCORE_ENVIRONMENT", environment)
    if key is not None:
        monkeypatch.setenv("ENCRYPTION_KEY", key)

    with pytest.raises(ValueError, match="ENCRYPTION_KEY"):
        load_settings()


@pytest.mark.parametrize("environment", ["development", "Testing"])
def test_local_worker_accepts_example_key(monkeypatch, environment):
    monkeypatch.setenv("ASPNETCORE_ENVIRONMENT", environment)
    monkeypatch.delenv("ENCRYPTION_KEY", raising=False)
    assert load_settings().encryption_key == "0123456789abcdef0123456789abcdef"


def test_deployed_worker_preserves_configured_key(monkeypatch):
    monkeypatch.setenv("ASPNETCORE_ENVIRONMENT", "Production")
    monkeypatch.setenv("ENCRYPTION_KEY", "a separately configured encryption passphrase")
    assert load_settings().encryption_key == "a separately configured encryption passphrase"
