using System.Text;

namespace ModelForge.Api.Infrastructure;

internal static class StartupSecrets
{
    internal static void Validate(JwtOptions jwt, EncryptionOptions encryption)
    {
        if (IsPlaceholder(jwt.Secret) || Encoding.UTF8.GetByteCount(jwt.Secret.Trim()) < 32)
        {
            throw new InvalidOperationException("Set Jwt:Secret to a private signing key of at least 32 UTF-8 bytes.");
        }

        if (IsPlaceholder(encryption.Key))
        {
            throw new InvalidOperationException("Set Encryption:Key to a private encryption key shared with the worker.");
        }
    }

    private static bool IsPlaceholder(string value) => value.Trim() is
        "" or "change-me" or "change-me-with-a-very-long-secret-value" or
        "change-me-with-a-long-random-secret-for-production" or "0123456789abcdef0123456789abcdef";
}
