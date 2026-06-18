using System.ComponentModel.DataAnnotations;

namespace ModelForge.Api.Domain;

public enum ModelProvider
{
    Mock,
    Ollama,
    LmStudio,
    OpenAiCompatible,
    CustomHttp
}

public enum ConnectionHealth
{
    Unknown,
    Healthy,
    Degraded,
    Failed
}

public enum SuiteVisibility
{
    Private,
    Team,
    Public
}

public enum EvaluationType
{
    Keywords,
    Json,
    Classification,
    Code,
    Format,
    Instruction,
    Custom
}

public enum RunStatus
{
    Queued,
    Running,
    Completed,
    Failed,
    Cancelled
}

public enum JobStatus
{
    Queued,
    Claimed,
    Running,
    Retrying,
    Completed,
    Failed,
    Cancelled,
    TimedOut
}

public enum RankingProfile
{
    Balanced,
    Quality,
    Speed,
    Stability,
    Custom
}

public abstract class EntityBase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    [MaxLength(40)]
    public string ConcurrencyToken { get; set; } = Guid.NewGuid().ToString("N");
}

public sealed class User : EntityBase
{
    [MaxLength(320)]
    public string Email { get; set; } = string.Empty;
    [MaxLength(200)]
    public string DisplayName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    [MaxLength(40)]
    public string Role { get; set; } = "member";
    public bool IsDemo { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
    public ICollection<ModelEndpoint> ModelEndpoints { get; set; } = [];
    public ICollection<BenchmarkSuite> BenchmarkSuites { get; set; } = [];
    public ICollection<BenchmarkRun> BenchmarkRuns { get; set; } = [];
    public ICollection<Tag> Tags { get; set; } = [];
    public ICollection<AuditLog> AuditLogs { get; set; } = [];
    public UserSettings? Settings { get; set; }
}

public sealed class RefreshToken : EntityBase
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(88)]
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    [MaxLength(120)]
    public string? ReplacedByTokenHash { get; set; }
    [MaxLength(80)]
    public string? CreatedByIp { get; set; }
    [MaxLength(80)]
    public string? RevokedByIp { get; set; }
}

public sealed class ModelEndpoint : EntityBase
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(160)]
    public string DisplayName { get; set; } = string.Empty;
    [MaxLength(800)]
    public string Description { get; set; } = string.Empty;
    public ModelProvider Provider { get; set; }
    [MaxLength(160)]
    public string ModelName { get; set; } = string.Empty;
    [MaxLength(1000)]
    public string BaseUrl { get; set; } = string.Empty;
    public string TagsJson { get; set; } = "[]";
    public int ContextWindow { get; set; }
    public bool SupportsStreaming { get; set; } = true;
    public bool SupportsJsonMode { get; set; }
    public int MaxOutputTokens { get; set; } = 1024;
    public int RequestTimeoutSeconds { get; set; } = 60;
    public bool IsEnabled { get; set; } = true;
    public bool IsFavorite { get; set; }
    public decimal? InputTokenPricePer1k { get; set; }
    public decimal? OutputTokenPricePer1k { get; set; }
    public DateTimeOffset? LastConnectionTestAt { get; set; }
    public ConnectionHealth ConnectionStatus { get; set; } = ConnectionHealth.Unknown;
    [MaxLength(500)]
    public string? ConnectionMessage { get; set; }

    public ModelEndpointSecret? Secret { get; set; }
    public ICollection<ModelEndpointTag> ModelEndpointTags { get; set; } = [];
    public ICollection<ProviderRequest> ProviderRequests { get; set; } = [];
    public ICollection<BenchmarkRunModel> RunModels { get; set; } = [];
}

public sealed class ModelEndpointSecret : EntityBase
{
    public Guid ModelEndpointId { get; set; }
    public ModelEndpoint ModelEndpoint { get; set; } = null!;
    public string EncryptedApiKey { get; set; } = string.Empty;
    [MaxLength(80)]
    public string MaskedApiKey { get; set; } = string.Empty;
}

public sealed class BenchmarkSuite : EntityBase
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(160)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(1200)]
    public string Description { get; set; } = string.Empty;
    [MaxLength(80)]
    public string Category { get; set; } = string.Empty;
    public SuiteVisibility Visibility { get; set; } = SuiteVisibility.Private;
    public string TagsJson { get; set; } = "[]";

    public ICollection<BenchmarkCase> Cases { get; set; } = [];
    public ICollection<BenchmarkSuiteTag> BenchmarkSuiteTags { get; set; } = [];
    public ICollection<BenchmarkRun> Runs { get; set; } = [];
}

public sealed class BenchmarkCase : EntityBase
{
    public Guid BenchmarkSuiteId { get; set; }
    public BenchmarkSuite BenchmarkSuite { get; set; } = null!;
    [MaxLength(160)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(1200)]
    public string Description { get; set; } = string.Empty;
    [MaxLength(80)]
    public string Category { get; set; } = string.Empty;
    public string SystemPrompt { get; set; } = string.Empty;
    public string UserPrompt { get; set; } = string.Empty;
    public string ExpectedKeywordsJson { get; set; } = "[]";
    public string ForbiddenKeywordsJson { get; set; } = "[]";
    [MaxLength(80)]
    public string ExpectedResponseFormat { get; set; } = "text";
    public string ExpectedJsonFieldsJson { get; set; } = "[]";
    public string JsonSchema { get; set; } = string.Empty;
    public int? MinimumLength { get; set; }
    public int? MaximumLength { get; set; }
    public int MaxDurationMs { get; set; } = 12000;
    public decimal Weight { get; set; } = 1m;
    public EvaluationType EvaluationType { get; set; } = EvaluationType.Keywords;
    [MaxLength(120)]
    public string? ExpectedClassification { get; set; }
    public string ExpectedCodeElementsJson { get; set; } = "[]";
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;

    public ICollection<BenchmarkJob> Jobs { get; set; } = [];
    public ICollection<BenchmarkResult> Results { get; set; } = [];
}

public sealed class BenchmarkRun : EntityBase
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid BenchmarkSuiteId { get; set; }
    public BenchmarkSuite BenchmarkSuite { get; set; } = null!;
    [MaxLength(160)]
    public string Name { get; set; } = string.Empty;
    public RunStatus Status { get; set; } = RunStatus.Queued;
    public bool CancellationRequested { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset LastActivityAt { get; set; } = DateTimeOffset.UtcNow;
    public decimal Temperature { get; set; } = 0.4m;
    public decimal TopP { get; set; } = 1m;
    public int MaxTokens { get; set; } = 768;
    public int? Seed { get; set; }
    public int Repetitions { get; set; } = 1;
    public int RequestTimeoutSeconds { get; set; } = 60;
    public bool UseStreaming { get; set; } = true;
    public int Parallelism { get; set; } = 2;
    public string? OverrideSystemPrompt { get; set; }
    public string StopSequencesJson { get; set; } = "[]";
    public int TotalJobs { get; set; }
    public int CompletedJobs { get; set; }
    public int SuccessfulJobs { get; set; }
    public int FailedJobs { get; set; }
    public decimal EstimatedCost { get; set; }
    public int EstimatedDurationSeconds { get; set; }
    public RankingProfile RankingProfile { get; set; } = RankingProfile.Balanced;
    [MaxLength(40)]
    public string Visibility { get; set; } = "private";

    public ICollection<BenchmarkRunModel> RunModels { get; set; } = [];
    public ICollection<BenchmarkJob> Jobs { get; set; } = [];
    public ICollection<BenchmarkResult> Results { get; set; } = [];
    public ICollection<ProviderRequest> ProviderRequests { get; set; } = [];
}

public sealed class BenchmarkRunModel : EntityBase
{
    public Guid BenchmarkRunId { get; set; }
    public BenchmarkRun BenchmarkRun { get; set; } = null!;
    public Guid ModelEndpointId { get; set; }
    public ModelEndpoint ModelEndpoint { get; set; } = null!;
    [MaxLength(160)]
    public string SnapshotDisplayName { get; set; } = string.Empty;
    public ModelProvider Provider { get; set; }
    [MaxLength(160)]
    public string ModelName { get; set; } = string.Empty;
    public decimal? InputTokenPricePer1k { get; set; }
    public decimal? OutputTokenPricePer1k { get; set; }

    public ICollection<BenchmarkJob> Jobs { get; set; } = [];
    public ICollection<BenchmarkResult> Results { get; set; } = [];
}

public sealed class BenchmarkJob : EntityBase
{
    public Guid BenchmarkRunId { get; set; }
    public BenchmarkRun BenchmarkRun { get; set; } = null!;
    public Guid BenchmarkRunModelId { get; set; }
    public BenchmarkRunModel BenchmarkRunModel { get; set; } = null!;
    public Guid BenchmarkCaseId { get; set; }
    public BenchmarkCase BenchmarkCase { get; set; } = null!;
    public int SequenceNumber { get; set; }
    public JobStatus Status { get; set; } = JobStatus.Queued;
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 3;
    public DateTimeOffset AvailableAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClaimedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? LastHeartbeatAt { get; set; }
    [MaxLength(120)]
    public string? WorkerId { get; set; }
    [MaxLength(80)]
    public string? ErrorType { get; set; }
    [MaxLength(1200)]
    public string? ErrorMessage { get; set; }
    [MaxLength(80)]
    public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");

    public BenchmarkResult? Result { get; set; }
}

public sealed class BenchmarkResult : EntityBase
{
    public Guid BenchmarkJobId { get; set; }
    public BenchmarkJob BenchmarkJob { get; set; } = null!;
    public Guid BenchmarkRunId { get; set; }
    public BenchmarkRun BenchmarkRun { get; set; } = null!;
    public Guid BenchmarkRunModelId { get; set; }
    public BenchmarkRunModel BenchmarkRunModel { get; set; } = null!;
    public Guid BenchmarkCaseId { get; set; }
    public BenchmarkCase BenchmarkCase { get; set; } = null!;
    public Guid? ProviderRequestId { get; set; }
    public ProviderRequest? ProviderRequest { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset EndedAt { get; set; }
    public int DurationMs { get; set; }
    public int TimeToFirstTokenMs { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int TotalTokens { get; set; }
    public decimal TokensPerSecond { get; set; }
    public bool TokensEstimated { get; set; }
    public int HttpStatusCode { get; set; }
    [MaxLength(80)]
    public string Provider { get; set; } = string.Empty;
    [MaxLength(160)]
    public string ModelName { get; set; } = string.Empty;
    public string ParametersJson { get; set; } = "{}";
    public string ResponseText { get; set; } = string.Empty;
    [MaxLength(80)]
    public string ResponseFormat { get; set; } = "text";
    [MaxLength(1200)]
    public string? ErrorMessage { get; set; }
    public int AttemptCount { get; set; }
    public bool IsSuccess { get; set; }
    public decimal QualityScore { get; set; }
    public decimal SpeedScore { get; set; }
    public decimal StabilityScore { get; set; }
    public decimal OverallScore { get; set; }
    public decimal? Cost { get; set; }

    public ICollection<EvaluationDetail> EvaluationDetails { get; set; } = [];
}

public sealed class EvaluationDetail : EntityBase
{
    public Guid BenchmarkResultId { get; set; }
    public BenchmarkResult BenchmarkResult { get; set; } = null!;
    [MaxLength(120)]
    public string RuleName { get; set; } = string.Empty;
    public bool Passed { get; set; }
    public decimal PointsAwarded { get; set; }
    public decimal PointsDeducted { get; set; }
    [MaxLength(1200)]
    public string Message { get; set; } = string.Empty;
    public string MetadataJson { get; set; } = "{}";
}

public sealed class ProviderRequest : EntityBase
{
    public Guid BenchmarkRunId { get; set; }
    public BenchmarkRun BenchmarkRun { get; set; } = null!;
    public Guid? BenchmarkJobId { get; set; }
    public BenchmarkJob? BenchmarkJob { get; set; }
    public Guid ModelEndpointId { get; set; }
    public ModelEndpoint ModelEndpoint { get; set; } = null!;
    [MaxLength(80)]
    public string Provider { get; set; } = string.Empty;
    [MaxLength(1000)]
    public string EndpointUrl { get; set; } = string.Empty;
    public string RequestBodyRedacted { get; set; } = "{}";
    public string ResponseBodySnippet { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    [MaxLength(1200)]
    public string? ErrorMessage { get; set; }
    public int DurationMs { get; set; }
}

public sealed class Tag : EntityBase
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(80)]
    public string Name { get; set; } = string.Empty;
    [MaxLength(80)]
    public string Slug { get; set; } = string.Empty;

    public ICollection<ModelEndpointTag> ModelEndpointTags { get; set; } = [];
    public ICollection<BenchmarkSuiteTag> BenchmarkSuiteTags { get; set; } = [];
}

public sealed class BenchmarkSuiteTag
{
    public Guid BenchmarkSuiteId { get; set; }
    public BenchmarkSuite BenchmarkSuite { get; set; } = null!;
    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}

public sealed class ModelEndpointTag
{
    public Guid ModelEndpointId { get; set; }
    public ModelEndpoint ModelEndpoint { get; set; } = null!;
    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}

public sealed class UserSettings : EntityBase
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(40)]
    public string Theme { get; set; } = "dark";
    [MaxLength(40)]
    public string PreferredRankingProfile { get; set; } = "Balanced";
    public bool EnableLocalProviders { get; set; } = true;
    public decimal DefaultTemperature { get; set; } = 0.4m;
    public int DefaultMaxTokens { get; set; } = 768;
}

public sealed class ApplicationSetting : EntityBase
{
    [MaxLength(120)]
    public string Key { get; set; } = string.Empty;
    [MaxLength(4000)]
    public string Value { get; set; } = string.Empty;
    [MaxLength(400)]
    public string Description { get; set; } = string.Empty;
}

public sealed class AuditLog : EntityBase
{
    public Guid? UserId { get; set; }
    public User? User { get; set; }
    [MaxLength(120)]
    public string Action { get; set; } = string.Empty;
    [MaxLength(120)]
    public string EntityType { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    [MaxLength(80)]
    public string CorrelationId { get; set; } = string.Empty;
    public string MetadataJson { get; set; } = "{}";
}
