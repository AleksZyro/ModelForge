using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ModelForge.Api.Contracts;
using ModelForge.Api.Domain;

namespace ModelForge.Api.Infrastructure;

public interface IAuthService
{
    Task<AuthSessionDto> RegisterAsync(RegisterRequest request, HttpContext httpContext, CancellationToken cancellationToken);
    Task<AuthSessionDto> LoginAsync(LoginRequest request, HttpContext httpContext, CancellationToken cancellationToken);
    Task<AuthSessionDto> RefreshAsync(HttpContext httpContext, CancellationToken cancellationToken);
    Task LogoutAsync(HttpContext httpContext, CancellationToken cancellationToken);
    Task<AuthUserDto> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<UserSettingsDto> UpdateSettingsAsync(Guid userId, UpdateUserSettingsRequest request, CancellationToken cancellationToken);
}

public interface IEncryptionService
{
    string Encrypt(string plaintext);
    string Decrypt(string ciphertext);
}

public sealed class EncryptionService(IOptions<EncryptionOptions> options) : IEncryptionService
{
    private readonly byte[] _key = DeriveKey(options.Value.Key);

    public string Encrypt(string plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var bytes = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[bytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(_key, tag.Length);
        aes.Encrypt(nonce, bytes, cipher, tag);

        return Convert.ToBase64String([.. nonce, .. tag, .. cipher]);
    }

    public string Decrypt(string ciphertext)
    {
        var payload = Convert.FromBase64String(ciphertext);
        var nonce = payload[..12];
        var tag = payload[12..28];
        var cipher = payload[28..];
        var plaintext = new byte[cipher.Length];

        using var aes = new AesGcm(_key, tag.Length);
        aes.Decrypt(nonce, cipher, tag, plaintext);
        return Encoding.UTF8.GetString(plaintext);
    }

    private static byte[] DeriveKey(string rawKey)
    {
        var utf8 = Encoding.UTF8.GetBytes(rawKey.Trim());
        if (utf8.Length == 32)
        {
            return utf8;
        }

        return SHA256.HashData(utf8);
    }
}

public sealed class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _options = options.Value;

    public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(User user)
    {
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(_options.AccessTokenMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Role, user.Role)
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    public (string PlainToken, string HashedToken, DateTimeOffset ExpiresAt) CreateRefreshToken()
    {
        var plain = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var hashed = HashToken(plain);
        return (plain, hashed, DateTimeOffset.UtcNow.AddDays(_options.RefreshTokenDays));
    }

    public static string HashToken(string token)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}

public sealed class AuthService(
    ModelForgeDbContext dbContext,
    TokenService tokenService) : IAuthService
{
    private const string AccessCookieName = "modelforge_access";
    private const string RefreshCookieName = "modelforge_refresh";

    public async Task<AuthSessionDto> RegisterAsync(RegisterRequest request, HttpContext httpContext, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await dbContext.Users.AnyAsync(x => x.Email == normalizedEmail, cancellationToken))
        {
            throw new ApiException(StatusCodes.Status409Conflict, "Email already exists", "A user with this email address already exists.");
        }

        var user = new User
        {
            Email = normalizedEmail,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = "member",
            Settings = CreateDefaultSettings()
        };

        dbContext.Users.Add(user);
        dbContext.AuditLogs.Add(CreateAuditLog(httpContext, user.Id, "auth.register", nameof(User), user.Id, new { user.Email }));
        await dbContext.SaveChangesAsync(cancellationToken);

        return await IssueSessionAsync(user, httpContext, cancellationToken);
    }

    public async Task<AuthSessionDto> LoginAsync(LoginRequest request, HttpContext httpContext, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await dbContext.Users
            .Include(x => x.Settings)
            .SingleOrDefaultAsync(x => x.Email == normalizedEmail, cancellationToken);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            throw new ApiException(StatusCodes.Status401Unauthorized, "Invalid credentials", "Email or password is incorrect.");
        }

        dbContext.AuditLogs.Add(CreateAuditLog(httpContext, user.Id, "auth.login", nameof(User), user.Id, new { user.Email }));
        await dbContext.SaveChangesAsync(cancellationToken);

        return await IssueSessionAsync(user, httpContext, cancellationToken);
    }

    public async Task<AuthSessionDto> RefreshAsync(HttpContext httpContext, CancellationToken cancellationToken)
    {
        if (!httpContext.Request.Cookies.TryGetValue(RefreshCookieName, out var refreshCookie) || string.IsNullOrWhiteSpace(refreshCookie))
        {
            throw new ApiException(StatusCodes.Status401Unauthorized, "Missing refresh token", "No refresh session is available.");
        }

        var refreshTokenHash = TokenService.HashToken(refreshCookie);
        var refreshToken = await dbContext.RefreshTokens
            .Include(x => x.User)
            .ThenInclude(x => x.Settings)
            .SingleOrDefaultAsync(x => x.TokenHash == refreshTokenHash, cancellationToken);

        if (refreshToken is null || refreshToken.ExpiresAt <= DateTimeOffset.UtcNow || refreshToken.RevokedAt.HasValue)
        {
            throw new ApiException(StatusCodes.Status401Unauthorized, "Invalid refresh token", "The refresh session is invalid or expired.");
        }

        refreshToken.RevokedAt = DateTimeOffset.UtcNow;
        refreshToken.RevokedByIp = httpContext.GetClientIp();

        return await IssueSessionAsync(refreshToken.User, httpContext, cancellationToken, refreshToken);
    }

    public async Task LogoutAsync(HttpContext httpContext, CancellationToken cancellationToken)
    {
        if (httpContext.Request.Cookies.TryGetValue(RefreshCookieName, out var refreshCookie) && !string.IsNullOrWhiteSpace(refreshCookie))
        {
            var refreshTokenHash = TokenService.HashToken(refreshCookie);
            var refreshToken = await dbContext.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == refreshTokenHash, cancellationToken);
            if (refreshToken is not null && !refreshToken.RevokedAt.HasValue)
            {
                refreshToken.RevokedAt = DateTimeOffset.UtcNow;
                refreshToken.RevokedByIp = httpContext.GetClientIp();
            }
        }

        DeleteCookie(httpContext.Response, AccessCookieName);
        DeleteCookie(httpContext.Response, RefreshCookieName);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<AuthUserDto> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .Include(x => x.Settings)
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "User not found", "The requested user could not be found.");

        return MapUser(user);
    }

    public async Task<UserSettingsDto> UpdateSettingsAsync(Guid userId, UpdateUserSettingsRequest request, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .Include(x => x.Settings)
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "User not found", "The requested user could not be found.");

        var settings = user.Settings ?? CreateDefaultSettings();
        settings.Theme = request.Theme;
        settings.PreferredRankingProfile = request.PreferredRankingProfile;
        settings.EnableLocalProviders = request.EnableLocalProviders;
        settings.DefaultTemperature = request.DefaultTemperature;
        settings.DefaultMaxTokens = request.DefaultMaxTokens;
        user.Settings = settings;

        dbContext.AuditLogs.Add(CreateAuditLog(new DefaultHttpContext(), user.Id, "settings.update", nameof(UserSettings), settings.Id, request));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapSettings(settings);
    }

    private async Task<AuthSessionDto> IssueSessionAsync(User user, HttpContext httpContext, CancellationToken cancellationToken, RefreshToken? replacedToken = null)
    {
        var (token, expiresAt) = tokenService.CreateAccessToken(user);
        var (refreshToken, refreshTokenHash, refreshExpiresAt) = tokenService.CreateRefreshToken();

        if (replacedToken is not null)
        {
            replacedToken.ReplacedByTokenHash = refreshTokenHash;
        }

        dbContext.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            ExpiresAt = refreshExpiresAt,
            CreatedByIp = httpContext.GetClientIp()
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        var secure = httpContext.Request.IsHttps;
        var sameSite = SameSiteMode.Lax;

        httpContext.Response.Cookies.Append(AccessCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            Secure = secure,
            SameSite = sameSite,
            Path = "/",
            Expires = expiresAt.UtcDateTime
        });

        httpContext.Response.Cookies.Append(RefreshCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            Secure = secure,
            SameSite = sameSite,
            Path = "/api/auth/refresh",
            Expires = refreshExpiresAt.UtcDateTime
        });

        return new AuthSessionDto(MapUser(user), expiresAt);
    }

    private static UserSettings CreateDefaultSettings()
    {
        return new UserSettings
        {
            Theme = "dark",
            PreferredRankingProfile = "Balanced",
            EnableLocalProviders = true,
            DefaultTemperature = 0.4m,
            DefaultMaxTokens = 768
        };
    }

    private static AuthUserDto MapUser(User user)
    {
        var settings = user.Settings ?? CreateDefaultSettings();
        return new AuthUserDto(user.Id, user.Email, user.DisplayName, user.Role, user.IsDemo, MapSettings(settings));
    }

    private static UserSettingsDto MapSettings(UserSettings settings)
    {
        return new UserSettingsDto(
            settings.Theme,
            settings.PreferredRankingProfile,
            settings.EnableLocalProviders,
            settings.DefaultTemperature,
            settings.DefaultMaxTokens);
    }

    private static void DeleteCookie(HttpResponse response, string key)
    {
        response.Cookies.Delete(key, new CookieOptions
        {
            HttpOnly = true,
            Path = "/"
        });
    }

    private static AuditLog CreateAuditLog(HttpContext context, Guid? userId, string action, string entityType, Guid? entityId, object metadata)
    {
        return new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            CorrelationId = context.GetCorrelationId(),
            MetadataJson = JsonColumn.Serialize(metadata)
        };
    }
}
