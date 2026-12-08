namespace ModelForge.Api.Infrastructure;

public sealed class ApplicationOptions
{
    public string FrontendUrl { get; set; } = "http://localhost:3000";
    public bool EnableLocalProviders { get; set; } = true;
    public string Version { get; set; } = "1.0.0-dev";
    public bool SeedDemoData { get; set; }
    public string DemoUserEmail { get; set; } = "demo@modelforge.local";
    public string DemoUserPassword { get; set; } = "ModelForge123!";
}

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "ModelForge";
    public string Audience { get; set; } = "ModelForge.Client";
    public string Secret { get; set; } = "change-me";
    public int AccessTokenMinutes { get; set; } = 20;
    public int RefreshTokenDays { get; set; } = 14;
}

public sealed class EncryptionOptions
{
    public string Key { get; set; } = "0123456789abcdef0123456789abcdef";
}

public sealed class WorkerOptions
{
    public int PollIntervalSeconds { get; set; } = 2;
    public int Concurrency { get; set; } = 2;
    public int MaxBenchmarkRetries { get; set; } = 3;
}
