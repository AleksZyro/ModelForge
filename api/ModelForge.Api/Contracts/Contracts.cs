using ModelForge.Api.Domain;

namespace ModelForge.Api.Contracts;

public sealed class QueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public string? SortBy { get; set; }
    public string SortDirection { get; set; } = "desc";
    public bool? IncludeDisabled { get; set; }
}

public sealed record PagedResponse<T>(IReadOnlyCollection<T> Items, int Page, int PageSize, int TotalCount);
public sealed record ApiMessageResponse(string Message);

public sealed class RegisterRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed record AuthUserDto(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    bool IsDemo,
    UserSettingsDto Settings);

public sealed record AuthSessionDto(AuthUserDto User, DateTimeOffset AccessTokenExpiresAt);

public sealed record UserSettingsDto(
    string Theme,
    string PreferredRankingProfile,
    bool EnableLocalProviders,
    decimal DefaultTemperature,
    int DefaultMaxTokens);

public sealed class UpdateUserSettingsRequest
{
    public string Theme { get; set; } = "dark";
    public string PreferredRankingProfile { get; set; } = "Balanced";
    public bool EnableLocalProviders { get; set; } = true;
    public decimal DefaultTemperature { get; set; } = 0.4m;
    public int DefaultMaxTokens { get; set; } = 768;
}

public sealed class UpsertModelRequest
{
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ModelProvider Provider { get; set; }
    public string ModelName { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = [];
    public int ContextWindow { get; set; } = 8192;
    public bool SupportsStreaming { get; set; } = true;
    public bool SupportsJsonMode { get; set; }
    public int MaxOutputTokens { get; set; } = 1024;
    public int RequestTimeoutSeconds { get; set; } = 60;
    public bool IsEnabled { get; set; } = true;
    public bool IsFavorite { get; set; }
    public string? ApiKey { get; set; }
    public decimal? InputTokenPricePer1k { get; set; }
    public decimal? OutputTokenPricePer1k { get; set; }
}

public sealed record ModelEndpointDto(
    Guid Id,
    string DisplayName,
    string Description,
    ModelProvider Provider,
    string ModelName,
    string BaseUrl,
    IReadOnlyCollection<string> Tags,
    int ContextWindow,
    bool SupportsStreaming,
    bool SupportsJsonMode,
    int MaxOutputTokens,
    int RequestTimeoutSeconds,
    bool IsEnabled,
    bool IsFavorite,
    decimal? InputTokenPricePer1k,
    decimal? OutputTokenPricePer1k,
    DateTimeOffset? LastConnectionTestAt,
    ConnectionHealth ConnectionStatus,
    string? ConnectionMessage,
    string? MaskedApiKey,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ModelConnectionResultDto(
    bool Success,
    string Message,
    ConnectionHealth Status,
    decimal DurationMs,
    IReadOnlyCollection<string>? AvailableModels = null,
    string? Preview = null);

public sealed class UpsertSuiteRequest
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = [];
    public SuiteVisibility Visibility { get; set; } = SuiteVisibility.Private;
}

public sealed class UpsertBenchmarkCaseRequest
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string SystemPrompt { get; set; } = string.Empty;
    public string UserPrompt { get; set; } = string.Empty;
    public List<string> ExpectedKeywords { get; set; } = [];
    public List<string> ForbiddenKeywords { get; set; } = [];
    public string ExpectedResponseFormat { get; set; } = "text";
    public List<string> ExpectedJsonFields { get; set; } = [];
    public string JsonSchema { get; set; } = string.Empty;
    public int? MinimumLength { get; set; }
    public int? MaximumLength { get; set; }
    public int MaxDurationMs { get; set; } = 12000;
    public decimal Weight { get; set; } = 1m;
    public EvaluationType EvaluationType { get; set; } = EvaluationType.Keywords;
    public string? ExpectedClassification { get; set; }
    public List<string> ExpectedCodeElements { get; set; } = [];
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
}

public sealed class ReorderCasesRequest
{
    public List<Guid> OrderedCaseIds { get; set; } = [];
}

public sealed class ImportSuiteRequest
{
    public string JsonPayload { get; set; } = string.Empty;
}

public sealed record BenchmarkCaseDto(
    Guid Id,
    string Name,
    string Description,
    string Category,
    string SystemPrompt,
    string UserPrompt,
    IReadOnlyCollection<string> ExpectedKeywords,
    IReadOnlyCollection<string> ForbiddenKeywords,
    string ExpectedResponseFormat,
    IReadOnlyCollection<string> ExpectedJsonFields,
    string JsonSchema,
    int? MinimumLength,
    int? MaximumLength,
    int MaxDurationMs,
    decimal Weight,
    EvaluationType EvaluationType,
    string? ExpectedClassification,
    IReadOnlyCollection<string> ExpectedCodeElements,
    int SortOrder,
    bool IsEnabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record BenchmarkSuiteDto(
    Guid Id,
    string Name,
    string Description,
    string Category,
    IReadOnlyCollection<string> Tags,
    SuiteVisibility Visibility,
    int CaseCount,
    AuthUserDto Creator,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyCollection<BenchmarkCaseDto>? Cases = null);

public sealed class CreateRunRequest
{
    public Guid SuiteId { get; set; }
    public List<Guid> ModelIds { get; set; } = [];
    public string? Name { get; set; }
    public decimal Temperature { get; set; } = 0.4m;
    public decimal TopP { get; set; } = 1m;
    public int MaxTokens { get; set; } = 768;
    public int? Seed { get; set; }
    public int Repetitions { get; set; } = 1;
    public int RequestTimeoutSeconds { get; set; } = 60;
    public bool UseStreaming { get; set; } = true;
    public int Parallelism { get; set; } = 2;
    public string? OverrideSystemPrompt { get; set; }
    public List<string> StopSequences { get; set; } = [];
    public RankingProfile RankingProfile { get; set; } = RankingProfile.Balanced;
}

public sealed record RunJobCountsDto(int Total, int Completed, int Successful, int Failed, int Queued, int Running, int Retrying, int Cancelled);

public sealed record RunModelSummaryDto(
    Guid RunModelId,
    Guid ModelId,
    string DisplayName,
    ModelProvider Provider,
    string ModelName,
    decimal AverageOverallScore,
    decimal AverageQualityScore,
    decimal AverageSpeedScore,
    decimal AverageStabilityScore,
    decimal AverageDurationMs,
    decimal AverageTtftMs,
    decimal AverageTokensPerSecond,
    decimal SuccessRate,
    decimal ErrorRate,
    decimal AverageCost,
    int SuccessfulTests,
    int FailedTests);

public sealed record EvaluationDetailDto(
    string RuleName,
    bool Passed,
    decimal PointsAwarded,
    decimal PointsDeducted,
    string Message,
    string MetadataJson);

public sealed record RunResultDto(
    Guid ResultId,
    Guid JobId,
    Guid CaseId,
    string CaseName,
    string Category,
    Guid ModelId,
    string ModelDisplayName,
    string ResponseText,
    string ResponseFormat,
    bool IsSuccess,
    int HttpStatusCode,
    int DurationMs,
    int TimeToFirstTokenMs,
    int InputTokens,
    int OutputTokens,
    int TotalTokens,
    decimal TokensPerSecond,
    bool TokensEstimated,
    decimal QualityScore,
    decimal SpeedScore,
    decimal StabilityScore,
    decimal OverallScore,
    decimal? Cost,
    string? ErrorMessage,
    IReadOnlyCollection<EvaluationDetailDto> EvaluationDetails);

public sealed record RunSummaryDto(
    Guid Id,
    string Name,
    RunStatus Status,
    string SuiteName,
    int TotalJobs,
    int CompletedJobs,
    int FailedJobs,
    int SuccessfulJobs,
    bool CancellationRequested,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset LastActivityAt,
    decimal EstimatedCost,
    int EstimatedDurationSeconds);

public sealed record RunDetailDto(
    Guid Id,
    string Name,
    RunStatus Status,
    bool CancellationRequested,
    BenchmarkSuiteDto Suite,
    RunJobCountsDto JobCounts,
    decimal Temperature,
    decimal TopP,
    int MaxTokens,
    int? Seed,
    int Repetitions,
    int RequestTimeoutSeconds,
    bool UseStreaming,
    int Parallelism,
    string? OverrideSystemPrompt,
    IReadOnlyCollection<string> StopSequences,
    RankingProfile RankingProfile,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset LastActivityAt,
    decimal EstimatedCost,
    int EstimatedDurationSeconds,
    IReadOnlyCollection<RunModelSummaryDto> Models,
    IReadOnlyCollection<RunResultDto> Results);

public sealed record ComparisonWeightsDto(decimal Quality, decimal Speed, decimal Stability);

public sealed record ComparisonEntryDto(
    Guid ModelId,
    string DisplayName,
    ModelProvider Provider,
    string ModelName,
    int Rank,
    decimal OverallScore,
    decimal QualityScore,
    decimal SpeedScore,
    decimal StabilityScore,
    decimal AverageResponseTime,
    decimal AverageTtft,
    decimal TokensPerSecond,
    decimal SuccessRate,
    decimal ErrorRate,
    decimal AverageCost,
    int SuccessfulTests,
    int FailedTests);

public sealed record CaseComparisonDto(
    Guid CaseId,
    string CaseName,
    string Category,
    IReadOnlyCollection<RunResultDto> Responses);

public sealed record RunComparisonDto(
    Guid RunId,
    string Profile,
    ComparisonWeightsDto Weights,
    IReadOnlyCollection<ComparisonEntryDto> Rankings,
    IReadOnlyCollection<CaseComparisonDto> CaseComparisons);

public sealed record DashboardKpiDto(string Label, string Value, string Hint, string Trend);
public sealed record DashboardChartPointDto(string Label, decimal Value, string Series);
public sealed record DashboardActivityDto(Guid RunId, string Name, RunStatus Status, string SuiteName, DateTimeOffset Timestamp, int CompletedJobs, int TotalJobs);

public sealed record DashboardDto(
    IReadOnlyCollection<DashboardKpiDto> Kpis,
    IReadOnlyCollection<DashboardChartPointDto> ResponseTimeSeries,
    IReadOnlyCollection<DashboardChartPointDto> QualityByModel,
    IReadOnlyCollection<DashboardChartPointDto> TokensPerSecond,
    IReadOnlyCollection<DashboardChartPointDto> ErrorRate,
    IReadOnlyCollection<DashboardChartPointDto> ModelRanking,
    IReadOnlyCollection<DashboardChartPointDto> RunsPerDay,
    IReadOnlyCollection<DashboardActivityDto> RecentRuns,
    IReadOnlyCollection<DashboardActivityDto> RunningRuns);

public sealed class PlaygroundCompletionRequest
{
    public Guid ModelId { get; set; }
    public string SystemPrompt { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public decimal Temperature { get; set; } = 0.4m;
    public int MaxTokens { get; set; } = 512;
    public bool Stream { get; set; }
}

public sealed class PlaygroundCompareRequest
{
    public List<Guid> ModelIds { get; set; } = [];
    public string SystemPrompt { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public decimal Temperature { get; set; } = 0.4m;
    public int MaxTokens { get; set; } = 512;
    public bool Stream { get; set; }
}

public sealed record PlaygroundResponseDto(
    Guid ModelId,
    string ModelDisplayName,
    string Provider,
    string ModelName,
    string ResponseText,
    int DurationMs,
    int TimeToFirstTokenMs,
    int OutputTokens,
    bool TokensEstimated,
    bool Success,
    string? ErrorMessage);

public sealed record ReportExportDto(
    RunDetailDto Run,
    RunComparisonDto Comparison,
    IReadOnlyCollection<DashboardChartPointDto> CategoryScores);

public sealed record SystemStatusDto(
    string ApiStatus,
    string DatabaseStatus,
    string WorkerStatus,
    DateTimeOffset? LastWorkerActivityAt,
    int QueuedJobs,
    int RunningJobs,
    string Version);
