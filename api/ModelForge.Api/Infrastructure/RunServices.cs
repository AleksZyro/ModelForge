using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModelForge.Api.Contracts;
using ModelForge.Api.Domain;
using ModelForge.Api.Hubs;

namespace ModelForge.Api.Infrastructure;

public interface IRunService
{
    Task<PagedResponse<RunSummaryDto>> GetRunsAsync(Guid userId, QueryParameters query, CancellationToken cancellationToken);
    Task<RunDetailDto> GetRunAsync(Guid userId, Guid runId, CancellationToken cancellationToken);
    Task<RunSummaryDto> CreateRunAsync(Guid userId, CreateRunRequest request, CancellationToken cancellationToken);
    Task CancelRunAsync(Guid userId, Guid runId, CancellationToken cancellationToken);
    Task<RunSummaryDto> RetryRunAsync(Guid userId, Guid runId, CancellationToken cancellationToken);
    Task DeleteRunAsync(Guid userId, Guid runId, CancellationToken cancellationToken);
    Task<RunComparisonDto> GetComparisonAsync(Guid userId, Guid runId, string? profile, decimal? qualityWeight, decimal? speedWeight, decimal? stabilityWeight, CancellationToken cancellationToken);
}

public interface IDashboardService
{
    Task<DashboardDto> GetDashboardAsync(Guid userId, CancellationToken cancellationToken);
}

public interface IReportService
{
    Task<ReportExportDto> GetReportAsync(Guid userId, Guid runId, CancellationToken cancellationToken);
    Task<string> GetJsonAsync(Guid userId, Guid runId, CancellationToken cancellationToken);
    Task<string> GetCsvAsync(Guid userId, Guid runId, CancellationToken cancellationToken);
    Task<string> GetMarkdownAsync(Guid userId, Guid runId, CancellationToken cancellationToken);
    Task<string> GetPrintHtmlAsync(Guid userId, Guid runId, CancellationToken cancellationToken);
}

public interface ISystemStatusService
{
    Task<SystemStatusDto> GetStatusAsync(CancellationToken cancellationToken);
}

public sealed class RunService(
    ModelForgeDbContext dbContext,
    IBenchmarkSuiteService benchmarkSuiteService,
    IModelCatalogService modelCatalogService,
    IOptions<WorkerOptions> workerOptions) : IRunService
{
    public async Task<PagedResponse<RunSummaryDto>> GetRunsAsync(Guid userId, QueryParameters query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);
        var source = dbContext.BenchmarkRuns
            .AsNoTracking()
            .Include(x => x.BenchmarkSuite)
            .Where(x => x.UserId == userId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLowerInvariant();
            source = source.Where(x => x.Name.ToLower().Contains(search) || x.BenchmarkSuite.Name.ToLower().Contains(search));
        }

        var totalCount = await source.CountAsync(cancellationToken);
        List<BenchmarkRun> items;
        if (IsSqliteProvider() && !string.Equals(query.SortBy, "status", StringComparison.OrdinalIgnoreCase))
        {
            items = (await source.ToListAsync(cancellationToken))
                .OrderByDescending(x => x.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();
        }
        else
        {
            source = query.SortBy?.ToLowerInvariant() switch
            {
                "status" => query.SortDirection == "asc" ? source.OrderBy(x => x.Status) : source.OrderByDescending(x => x.Status),
                _ => source.OrderByDescending(x => x.CreatedAt)
            };

            items = await source.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        }

        return new PagedResponse<RunSummaryDto>(items.Select(MapRunSummary).ToArray(), page, pageSize, totalCount);
    }

    public async Task<RunDetailDto> GetRunAsync(Guid userId, Guid runId, CancellationToken cancellationToken)
    {
        var run = await LoadOwnedRunAsync(userId, runId, cancellationToken);
        return await MapRunDetailAsync(run, cancellationToken);
    }

    public async Task<RunSummaryDto> CreateRunAsync(Guid userId, CreateRunRequest request, CancellationToken cancellationToken)
    {
        var suite = await benchmarkSuiteService.GetOwnedEntityAsync(userId, request.SuiteId, cancellationToken);
        var cases = suite.Cases.Where(x => x.IsEnabled).OrderBy(x => x.SortOrder).ToArray();
        if (cases.Length == 0)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "No benchmark cases", "The selected benchmark suite does not contain any enabled test cases.");
        }

        var models = new List<ModelEndpoint>();
        foreach (var modelId in request.ModelIds.Distinct())
        {
            models.Add(await modelCatalogService.GetOwnedEntityAsync(userId, modelId, cancellationToken));
        }

        if (models.Count == 0)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "No models selected", "At least one model must be selected.");
        }

        var run = new BenchmarkRun
        {
            UserId = userId,
            BenchmarkSuiteId = suite.Id,
            Name = string.IsNullOrWhiteSpace(request.Name)
                ? $"{suite.Name} · {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm}"
                : request.Name.Trim(),
            Status = RunStatus.Queued,
            Temperature = request.Temperature,
            TopP = request.TopP,
            MaxTokens = request.MaxTokens,
            Seed = request.Seed,
            Repetitions = request.Repetitions,
            RequestTimeoutSeconds = request.RequestTimeoutSeconds,
            UseStreaming = request.UseStreaming,
            Parallelism = request.Parallelism,
            OverrideSystemPrompt = request.OverrideSystemPrompt,
            StopSequencesJson = JsonColumn.Serialize(request.StopSequences),
            RankingProfile = request.RankingProfile
        };

        foreach (var model in models)
        {
            run.RunModels.Add(new BenchmarkRunModel
            {
                ModelEndpointId = model.Id,
                SnapshotDisplayName = model.DisplayName,
                Provider = model.Provider,
                ModelName = model.ModelName,
                InputTokenPricePer1k = model.InputTokenPricePer1k,
                OutputTokenPricePer1k = model.OutputTokenPricePer1k
            });
        }

        var runModels = run.RunModels.ToArray();
        var sequenceNumber = 0;
        foreach (var runModel in runModels)
        {
            foreach (var benchmarkCase in cases)
            {
                for (var repetition = 0; repetition < request.Repetitions; repetition++)
                {
                    run.Jobs.Add(new BenchmarkJob
                    {
                        BenchmarkRun = run,
                        BenchmarkRunModel = runModel,
                        BenchmarkCaseId = benchmarkCase.Id,
                        SequenceNumber = sequenceNumber++,
                        Status = JobStatus.Queued,
                        MaxAttempts = workerOptions.Value.MaxBenchmarkRetries,
                        AvailableAt = DateTimeOffset.UtcNow
                    });
                }
            }
        }

        run.TotalJobs = run.Jobs.Count;
        run.EstimatedDurationSeconds = EstimateDurationSeconds(run, models.Count, cases.Length);
        run.EstimatedCost = EstimateCost(run, cases.Length);

        dbContext.BenchmarkRuns.Add(run);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapRunSummary(run);
    }

    public async Task CancelRunAsync(Guid userId, Guid runId, CancellationToken cancellationToken)
    {
        var run = await LoadOwnedRunAsync(userId, runId, cancellationToken);
        if (run.Status is RunStatus.Completed or RunStatus.Cancelled or RunStatus.Failed)
        {
            return;
        }

        run.CancellationRequested = true;
        run.LastActivityAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<RunSummaryDto> RetryRunAsync(Guid userId, Guid runId, CancellationToken cancellationToken)
    {
        var run = await LoadOwnedRunAsync(userId, runId, cancellationToken);
        var request = new CreateRunRequest
        {
            SuiteId = run.BenchmarkSuiteId,
            ModelIds = run.RunModels.Select(x => x.ModelEndpointId).ToList(),
            Name = $"{run.Name} Retry",
            Temperature = run.Temperature,
            TopP = run.TopP,
            MaxTokens = run.MaxTokens,
            Seed = run.Seed,
            Repetitions = run.Repetitions,
            RequestTimeoutSeconds = run.RequestTimeoutSeconds,
            UseStreaming = run.UseStreaming,
            Parallelism = run.Parallelism,
            OverrideSystemPrompt = run.OverrideSystemPrompt,
            StopSequences = JsonColumn.DeserializeStringArray(run.StopSequencesJson).ToList(),
            RankingProfile = run.RankingProfile
        };

        return await CreateRunAsync(userId, request, cancellationToken);
    }

    public async Task DeleteRunAsync(Guid userId, Guid runId, CancellationToken cancellationToken)
    {
        var run = await LoadOwnedRunAsync(userId, runId, cancellationToken);
        if (run.Status == RunStatus.Running)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "Run still active", "A running benchmark cannot be deleted.");
        }

        dbContext.BenchmarkRuns.Remove(run);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<RunComparisonDto> GetComparisonAsync(Guid userId, Guid runId, string? profile, decimal? qualityWeight, decimal? speedWeight, decimal? stabilityWeight, CancellationToken cancellationToken)
    {
        var run = await LoadOwnedRunAsync(userId, runId, cancellationToken);
        var results = await dbContext.BenchmarkResults
            .AsNoTracking()
            .Where(x => x.BenchmarkRunId == run.Id)
            .Include(x => x.BenchmarkCase)
            .Include(x => x.BenchmarkRunModel)
            .ToListAsync(cancellationToken);

        var weights = ResolveWeights(profile, qualityWeight, speedWeight, stabilityWeight);
        var rankedEntries = results
            .GroupBy(x => x.BenchmarkRunModel)
            .Select(group =>
            {
                var successCount = group.Count(x => x.IsSuccess);
                var totalCount = group.Count();
                var failureCount = totalCount - successCount;
                var qualityScore = group.DefaultIfEmpty().Average(x => x?.QualityScore ?? 0m);
                var speedScore = group.DefaultIfEmpty().Average(x => x?.SpeedScore ?? 0m);
                var stabilityScore = group.DefaultIfEmpty().Average(x => x?.StabilityScore ?? 0m);
                var overallScore = (qualityScore * weights.Quality + speedScore * weights.Speed + stabilityScore * weights.Stability) / 100m;
                var averageDuration = group.DefaultIfEmpty().Average(x => x?.DurationMs ?? 0);
                var averageTtft = group.DefaultIfEmpty().Average(x => x?.TimeToFirstTokenMs ?? 0);
                var averageTokensPerSecond = group.DefaultIfEmpty().Average(x => x?.TokensPerSecond ?? 0);
                var averageCost = group.Where(x => x.Cost.HasValue).DefaultIfEmpty().Average(x => x?.Cost ?? 0m);

                return new ComparisonEntryDto(
                    group.Key.ModelEndpointId,
                    group.Key.SnapshotDisplayName,
                    group.Key.Provider,
                    group.Key.ModelName,
                    0,
                    decimal.Round(overallScore, 2),
                    decimal.Round(qualityScore, 2),
                    decimal.Round(speedScore, 2),
                    decimal.Round(stabilityScore, 2),
                    decimal.Round((decimal)averageDuration, 2),
                    decimal.Round((decimal)averageTtft, 2),
                    decimal.Round(averageTokensPerSecond, 2),
                    totalCount == 0 ? 0 : decimal.Round(successCount * 100m / totalCount, 2),
                    totalCount == 0 ? 0 : decimal.Round(failureCount * 100m / totalCount, 2),
                    decimal.Round(averageCost, 4),
                    successCount,
                    failureCount);
            })
            .OrderByDescending(x => x.OverallScore)
            .ThenByDescending(x => x.QualityScore)
            .Select((entry, index) => entry with { Rank = index + 1 })
            .ToArray();

        var caseComparisons = results
            .GroupBy(x => x.BenchmarkCase)
            .Select(group => new CaseComparisonDto(
                group.Key.Id,
                group.Key.Name,
                group.Key.Category,
                group.OrderByDescending(x => x.OverallScore).Select(MapResult).ToArray()))
            .OrderBy(x => x.Category)
            .ThenBy(x => x.CaseName)
            .ToArray();

        return new RunComparisonDto(
            run.Id,
            profile ?? run.RankingProfile.ToString(),
            new ComparisonWeightsDto(weights.Quality, weights.Speed, weights.Stability),
            rankedEntries,
            caseComparisons);
    }

    internal async Task<IReadOnlyCollection<Guid>> GetActiveRunIdsAsync(CancellationToken cancellationToken)
    {
        var source = dbContext.BenchmarkRuns
            .Where(x => x.Status == RunStatus.Queued || x.Status == RunStatus.Running || x.CancellationRequested)
            .Select(x => new { x.Id, x.LastActivityAt });

        if (IsSqliteProvider())
        {
            return (await source.ToListAsync(cancellationToken))
                .OrderByDescending(x => x.LastActivityAt)
                .Take(12)
                .Select(x => x.Id)
                .ToList();
        }

        return await source
            .OrderByDescending(x => x.LastActivityAt)
            .Select(x => x.Id)
            .Take(12)
            .ToListAsync(cancellationToken);
    }

    internal async Task<RunDetailDto> GetRunForBroadcastAsync(Guid runId, CancellationToken cancellationToken)
    {
        var run = await dbContext.BenchmarkRuns.AsNoTracking().SingleAsync(x => x.Id == runId, cancellationToken);
        return await GetRunAsync(run.UserId, runId, cancellationToken);
    }

    private async Task<BenchmarkRun> LoadOwnedRunAsync(Guid userId, Guid runId, CancellationToken cancellationToken)
    {
        return await dbContext.BenchmarkRuns
            .Include(x => x.BenchmarkSuite)
            .ThenInclude(x => x.User)
            .ThenInclude(x => x.Settings)
            .Include(x => x.BenchmarkSuite)
            .ThenInclude(x => x.Cases.OrderBy(c => c.SortOrder))
            .Include(x => x.RunModels)
            .SingleOrDefaultAsync(x => x.Id == runId && x.UserId == userId, cancellationToken)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "Run not found", "The requested benchmark run could not be found.");
    }

    private async Task<RunDetailDto> MapRunDetailAsync(BenchmarkRun run, CancellationToken cancellationToken)
    {
        var jobs = await dbContext.BenchmarkJobs
            .AsNoTracking()
            .Where(x => x.BenchmarkRunId == run.Id)
            .ToListAsync(cancellationToken);

        var results = await dbContext.BenchmarkResults
            .AsNoTracking()
            .Where(x => x.BenchmarkRunId == run.Id)
            .Include(x => x.BenchmarkCase)
            .Include(x => x.BenchmarkRunModel)
            .Include(x => x.EvaluationDetails)
            .ToListAsync(cancellationToken);

        var runModelSummaries = BuildRunModelSummaries(run.RunModels.ToArray(), results);
        var jobCounts = new RunJobCountsDto(
            jobs.Count,
            jobs.Count(x => x.Status is JobStatus.Completed or JobStatus.Failed or JobStatus.Cancelled or JobStatus.TimedOut),
            jobs.Count(x => x.Status == JobStatus.Completed),
            jobs.Count(x => x.Status is JobStatus.Failed or JobStatus.TimedOut),
            jobs.Count(x => x.Status == JobStatus.Queued),
            jobs.Count(x => x.Status is JobStatus.Claimed or JobStatus.Running),
            jobs.Count(x => x.Status == JobStatus.Retrying),
            jobs.Count(x => x.Status == JobStatus.Cancelled));

        var suite = new BenchmarkSuiteDto(
            run.BenchmarkSuite.Id,
            run.BenchmarkSuite.Name,
            run.BenchmarkSuite.Description,
            run.BenchmarkSuite.Category,
            JsonColumn.DeserializeStringArray(run.BenchmarkSuite.TagsJson),
            run.BenchmarkSuite.Visibility,
            run.BenchmarkSuite.Cases.Count,
            new AuthUserDto(
                run.BenchmarkSuite.User.Id,
                run.BenchmarkSuite.User.Email,
                run.BenchmarkSuite.User.DisplayName,
                run.BenchmarkSuite.User.Role,
                run.BenchmarkSuite.User.IsDemo,
                run.BenchmarkSuite.User.Settings is null
                    ? new UserSettingsDto("dark", "Balanced", true, 0.4m, 768)
                    : new UserSettingsDto(
                        run.BenchmarkSuite.User.Settings.Theme,
                        run.BenchmarkSuite.User.Settings.PreferredRankingProfile,
                        run.BenchmarkSuite.User.Settings.EnableLocalProviders,
                        run.BenchmarkSuite.User.Settings.DefaultTemperature,
                        run.BenchmarkSuite.User.Settings.DefaultMaxTokens)),
            run.BenchmarkSuite.CreatedAt,
            run.BenchmarkSuite.UpdatedAt,
            run.BenchmarkSuite.Cases.OrderBy(x => x.SortOrder).Select(caseEntity => new BenchmarkCaseDto(
                caseEntity.Id,
                caseEntity.Name,
                caseEntity.Description,
                caseEntity.Category,
                caseEntity.SystemPrompt,
                caseEntity.UserPrompt,
                JsonColumn.DeserializeStringArray(caseEntity.ExpectedKeywordsJson),
                JsonColumn.DeserializeStringArray(caseEntity.ForbiddenKeywordsJson),
                caseEntity.ExpectedResponseFormat,
                JsonColumn.DeserializeStringArray(caseEntity.ExpectedJsonFieldsJson),
                caseEntity.JsonSchema,
                caseEntity.MinimumLength,
                caseEntity.MaximumLength,
                caseEntity.MaxDurationMs,
                caseEntity.Weight,
                caseEntity.EvaluationType,
                caseEntity.ExpectedClassification,
                JsonColumn.DeserializeStringArray(caseEntity.ExpectedCodeElementsJson),
                caseEntity.SortOrder,
                caseEntity.IsEnabled,
                caseEntity.CreatedAt,
                caseEntity.UpdatedAt)).ToArray());

        return new RunDetailDto(
            run.Id,
            run.Name,
            run.Status,
            run.CancellationRequested,
            suite,
            jobCounts,
            run.Temperature,
            run.TopP,
            run.MaxTokens,
            run.Seed,
            run.Repetitions,
            run.RequestTimeoutSeconds,
            run.UseStreaming,
            run.Parallelism,
            run.OverrideSystemPrompt,
            JsonColumn.DeserializeStringArray(run.StopSequencesJson),
            run.RankingProfile,
            run.CreatedAt,
            run.StartedAt,
            run.CompletedAt,
            run.LastActivityAt,
            run.EstimatedCost,
            run.EstimatedDurationSeconds,
            runModelSummaries,
            results.OrderByDescending(x => x.StartedAt).Select(MapResult).ToArray());
    }

    private static IReadOnlyCollection<RunModelSummaryDto> BuildRunModelSummaries(IReadOnlyCollection<BenchmarkRunModel> runModels, IReadOnlyCollection<BenchmarkResult> results)
    {
        return runModels.Select(runModel =>
        {
            var modelResults = results.Where(x => x.BenchmarkRunModelId == runModel.Id).ToArray();
            var successCount = modelResults.Count(x => x.IsSuccess);
            var failureCount = modelResults.Length - successCount;

            return new RunModelSummaryDto(
                runModel.Id,
                runModel.ModelEndpointId,
                runModel.SnapshotDisplayName,
                runModel.Provider,
                runModel.ModelName,
                SafeAverage(modelResults.Select(x => x.OverallScore)),
                SafeAverage(modelResults.Select(x => x.QualityScore)),
                SafeAverage(modelResults.Select(x => x.SpeedScore)),
                SafeAverage(modelResults.Select(x => x.StabilityScore)),
                SafeAverage(modelResults.Select(x => (decimal)x.DurationMs)),
                SafeAverage(modelResults.Select(x => (decimal)x.TimeToFirstTokenMs)),
                SafeAverage(modelResults.Select(x => x.TokensPerSecond)),
                modelResults.Length == 0 ? 0 : decimal.Round(successCount * 100m / modelResults.Length, 2),
                modelResults.Length == 0 ? 0 : decimal.Round(failureCount * 100m / modelResults.Length, 2),
                SafeAverage(modelResults.Where(x => x.Cost.HasValue).Select(x => x.Cost!.Value)),
                successCount,
                failureCount);
        }).ToArray();
    }

    private static RunSummaryDto MapRunSummary(BenchmarkRun run)
    {
        return new RunSummaryDto(
            run.Id,
            run.Name,
            run.Status,
            run.BenchmarkSuite.Name,
            run.TotalJobs,
            run.CompletedJobs,
            run.FailedJobs,
            run.SuccessfulJobs,
            run.CancellationRequested,
            run.CreatedAt,
            run.StartedAt,
            run.CompletedAt,
            run.LastActivityAt,
            run.EstimatedCost,
            run.EstimatedDurationSeconds);
    }

    private static RunResultDto MapResult(BenchmarkResult result)
    {
        return new RunResultDto(
            result.Id,
            result.BenchmarkJobId,
            result.BenchmarkCaseId,
            result.BenchmarkCase.Name,
            result.BenchmarkCase.Category,
            result.BenchmarkRunModel.ModelEndpointId,
            result.BenchmarkRunModel.SnapshotDisplayName,
            result.ResponseText,
            result.ResponseFormat,
            result.IsSuccess,
            result.HttpStatusCode,
            result.DurationMs,
            result.TimeToFirstTokenMs,
            result.InputTokens,
            result.OutputTokens,
            result.TotalTokens,
            result.TokensPerSecond,
            result.TokensEstimated,
            result.QualityScore,
            result.SpeedScore,
            result.StabilityScore,
            result.OverallScore,
            result.Cost,
            result.ErrorMessage,
            result.EvaluationDetails.Select(detail => new EvaluationDetailDto(
                detail.RuleName,
                detail.Passed,
                detail.PointsAwarded,
                detail.PointsDeducted,
                detail.Message,
                detail.MetadataJson)).ToArray());
    }

    private static ComparisonWeightsDto ResolveWeights(string? profile, decimal? qualityWeight, decimal? speedWeight, decimal? stabilityWeight)
    {
        if (string.Equals(profile, "custom", StringComparison.OrdinalIgnoreCase))
        {
            var quality = qualityWeight ?? 40m;
            var speed = speedWeight ?? 30m;
            var stability = stabilityWeight ?? 30m;
            if (quality + speed + stability != 100m)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, "Invalid comparison weights", "Custom ranking weights must add up to 100.");
            }

            return new ComparisonWeightsDto(quality, speed, stability);
        }

        return profile?.ToLowerInvariant() switch
        {
            "quality" => new ComparisonWeightsDto(70m, 10m, 20m),
            "speed" => new ComparisonWeightsDto(20m, 60m, 20m),
            "stability" => new ComparisonWeightsDto(25m, 15m, 60m),
            _ => new ComparisonWeightsDto(40m, 30m, 30m)
        };
    }

    private static decimal EstimateCost(BenchmarkRun run, int caseCount)
    {
        return decimal.Round(run.RunModels.Sum(model =>
        {
            var expectedInput = 350m * caseCount * run.Repetitions;
            var expectedOutput = run.MaxTokens * 0.45m * caseCount * run.Repetitions;
            var inputCost = (model.InputTokenPricePer1k ?? 0m) * (expectedInput / 1000m);
            var outputCost = (model.OutputTokenPricePer1k ?? 0m) * (expectedOutput / 1000m);
            return inputCost + outputCost;
        }), 4);
    }

    private static int EstimateDurationSeconds(BenchmarkRun run, int modelCount, int caseCount)
    {
        var totalRequests = Math.Max(1, modelCount * caseCount * run.Repetitions);
        var averagePerRequest = Math.Max(2, run.RequestTimeoutSeconds / 2);
        return (int)Math.Ceiling(totalRequests * averagePerRequest / (decimal)Math.Max(1, run.Parallelism));
    }

    private static decimal SafeAverage(IEnumerable<decimal> values)
    {
        var array = values.ToArray();
        return array.Length == 0 ? 0 : decimal.Round(array.Average(), 2);
    }

    private bool IsSqliteProvider()
    {
        return string.Equals(dbContext.Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal);
    }
}

public sealed class DashboardService(ModelForgeDbContext dbContext) : IDashboardService
{
    public async Task<DashboardDto> GetDashboardAsync(Guid userId, CancellationToken cancellationToken)
    {
        var models = await dbContext.ModelEndpoints.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        var suites = await dbContext.BenchmarkSuites.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        var runs = await dbContext.BenchmarkRuns.Include(x => x.BenchmarkSuite).Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        var results = await dbContext.BenchmarkResults
            .AsNoTracking()
            .Where(x => x.BenchmarkRun.UserId == userId)
            .Include(x => x.BenchmarkRunModel)
            .ToListAsync(cancellationToken);

        var registeredModels = models.Count;
        var activeEndpoints = models.Count(x => x.IsEnabled);
        var successfulTests = results.Count(x => x.IsSuccess);
        var failedTests = results.Count - successfulTests;
        var bestModel = results.GroupBy(x => x.BenchmarkRunModel.SnapshotDisplayName).OrderByDescending(g => g.Average(x => x.OverallScore)).FirstOrDefault()?.Key ?? "n/a";
        var fastestModel = results.GroupBy(x => x.BenchmarkRunModel.SnapshotDisplayName).OrderBy(g => g.Average(x => x.DurationMs)).FirstOrDefault()?.Key ?? "n/a";
        var stableModel = results.GroupBy(x => x.BenchmarkRunModel.SnapshotDisplayName).OrderByDescending(g => g.Average(x => x.StabilityScore)).FirstOrDefault()?.Key ?? "n/a";

        var kpis = new[]
        {
            new DashboardKpiDto("Registered models", registeredModels.ToString(CultureInfo.InvariantCulture), "All configured providers", activeEndpoints > 0 ? $"{activeEndpoints} active" : "No active endpoints"),
            new DashboardKpiDto("Benchmark suites", suites.Count.ToString(CultureInfo.InvariantCulture), "Collections ready for execution", $"{suites.Count} collections"),
            new DashboardKpiDto("Benchmark runs", runs.Count.ToString(CultureInfo.InvariantCulture), "All historical executions", $"{runs.Count(x => x.Status == RunStatus.Running)} running"),
            new DashboardKpiDto("Successful tests", successfulTests.ToString(CultureInfo.InvariantCulture), "Completed answers without provider failure", $"{failedTests} failed"),
            new DashboardKpiDto("Average response time", results.Count == 0 ? "n/a" : $"{results.Average(x => x.DurationMs):0} ms", "Across all benchmarked answers", results.Count == 0 ? "No data yet" : $"{results.Average(x => x.TimeToFirstTokenMs):0} ms TTFT"),
            new DashboardKpiDto("Average quality", results.Count == 0 ? "n/a" : $"{results.Average(x => x.QualityScore):0.0}", "Rule-based evaluation score", results.Count == 0 ? "No data yet" : $"{results.Average(x => x.TokensPerSecond):0.0} tok/s"),
            new DashboardKpiDto("Best model", bestModel, "Highest overall benchmark score", fastestModel),
            new DashboardKpiDto("Most stable", stableModel, "Highest stability score", $"{results.Count(x => x.IsSuccess)}/{Math.Max(1, results.Count)} successful")
        };

        var responseTimeSeries = results
            .GroupBy(x => x.StartedAt.UtcDateTime.Date)
            .OrderBy(x => x.Key)
            .Select(group => new DashboardChartPointDto(group.Key.ToString("MM-dd"), decimal.Round(group.Average(x => (decimal)x.DurationMs), 2), "Response time"))
            .ToArray();

        var qualityByModel = results
            .GroupBy(x => x.BenchmarkRunModel.SnapshotDisplayName)
            .Select(group => new DashboardChartPointDto(group.Key, decimal.Round(group.Average(x => x.QualityScore), 2), "Quality"))
            .OrderByDescending(x => x.Value)
            .ToArray();

        var tokensPerSecond = results
            .GroupBy(x => x.BenchmarkRunModel.SnapshotDisplayName)
            .Select(group => new DashboardChartPointDto(group.Key, decimal.Round(group.Average(x => x.TokensPerSecond), 2), "Tokens per second"))
            .OrderByDescending(x => x.Value)
            .ToArray();

        var errorRate = results
            .GroupBy(x => x.BenchmarkRunModel.SnapshotDisplayName)
            .Select(group => new DashboardChartPointDto(group.Key, decimal.Round(group.Count(x => !x.IsSuccess) * 100m / group.Count(), 2), "Error rate"))
            .OrderByDescending(x => x.Value)
            .ToArray();

        var modelRanking = results
            .GroupBy(x => x.BenchmarkRunModel.SnapshotDisplayName)
            .Select(group => new DashboardChartPointDto(group.Key, decimal.Round(group.Average(x => x.OverallScore), 2), "Ranking"))
            .OrderByDescending(x => x.Value)
            .ToArray();

        var runsPerDay = runs
            .GroupBy(x => x.CreatedAt.UtcDateTime.Date)
            .OrderBy(x => x.Key)
            .Select(group => new DashboardChartPointDto(group.Key.ToString("MM-dd"), group.Count(), "Runs"))
            .ToArray();

        var recentRuns = runs
            .OrderByDescending(x => x.LastActivityAt)
            .Take(8)
            .Select(run => new DashboardActivityDto(run.Id, run.Name, run.Status, run.BenchmarkSuite.Name, run.LastActivityAt, run.CompletedJobs, run.TotalJobs))
            .ToArray();

        var runningRuns = runs
            .Where(x => x.Status == RunStatus.Running || x.Status == RunStatus.Queued)
            .OrderByDescending(x => x.LastActivityAt)
            .Take(8)
            .Select(run => new DashboardActivityDto(run.Id, run.Name, run.Status, run.BenchmarkSuite.Name, run.LastActivityAt, run.CompletedJobs, run.TotalJobs))
            .ToArray();

        return new DashboardDto(kpis, responseTimeSeries, qualityByModel, tokensPerSecond, errorRate, modelRanking, runsPerDay, recentRuns, runningRuns);
    }
}

public sealed class ReportService(IRunService runService) : IReportService
{
    public async Task<ReportExportDto> GetReportAsync(Guid userId, Guid runId, CancellationToken cancellationToken)
    {
        var run = await runService.GetRunAsync(userId, runId, cancellationToken);
        var comparison = await runService.GetComparisonAsync(userId, runId, run.RankingProfile.ToString(), null, null, null, cancellationToken);
        var categoryScores = run.Results
            .GroupBy(x => x.Category)
            .Select(group => new DashboardChartPointDto(group.Key, decimal.Round(group.Average(x => x.OverallScore), 2), "Category"))
            .OrderByDescending(x => x.Value)
            .ToArray();

        return new ReportExportDto(run, comparison, categoryScores);
    }

    public async Task<string> GetJsonAsync(Guid userId, Guid runId, CancellationToken cancellationToken)
    {
        var report = await GetReportAsync(userId, runId, cancellationToken);
        return System.Text.Json.JsonSerializer.Serialize(report, JsonDefaults.Options);
    }

    public async Task<string> GetCsvAsync(Guid userId, Guid runId, CancellationToken cancellationToken)
    {
        var report = await GetReportAsync(userId, runId, cancellationToken);
        var builder = new StringBuilder();
        builder.AppendLine("model,case,category,success,duration_ms,ttft_ms,input_tokens,output_tokens,total_tokens,tokens_per_second,quality_score,speed_score,stability_score,overall_score,error");
        foreach (var result in report.Run.Results)
        {
            builder.AppendLine(string.Join(',', new[]
            {
                EscapeCsv(result.ModelDisplayName),
                EscapeCsv(result.CaseName),
                EscapeCsv(result.Category),
                result.IsSuccess.ToString(CultureInfo.InvariantCulture),
                result.DurationMs.ToString(CultureInfo.InvariantCulture),
                result.TimeToFirstTokenMs.ToString(CultureInfo.InvariantCulture),
                result.InputTokens.ToString(CultureInfo.InvariantCulture),
                result.OutputTokens.ToString(CultureInfo.InvariantCulture),
                result.TotalTokens.ToString(CultureInfo.InvariantCulture),
                result.TokensPerSecond.ToString(CultureInfo.InvariantCulture),
                result.QualityScore.ToString(CultureInfo.InvariantCulture),
                result.SpeedScore.ToString(CultureInfo.InvariantCulture),
                result.StabilityScore.ToString(CultureInfo.InvariantCulture),
                result.OverallScore.ToString(CultureInfo.InvariantCulture),
                EscapeCsv(result.ErrorMessage ?? string.Empty)
            }));
        }

        return builder.ToString();
    }

    public async Task<string> GetMarkdownAsync(Guid userId, Guid runId, CancellationToken cancellationToken)
    {
        var report = await GetReportAsync(userId, runId, cancellationToken);
        var builder = new StringBuilder();
        builder.AppendLine($"# {report.Run.Name}");
        builder.AppendLine();
        builder.AppendLine($"- Suite: **{report.Run.Suite.Name}**");
        builder.AppendLine($"- Status: **{report.Run.Status}**");
        builder.AppendLine($"- Created: **{report.Run.CreatedAt:O}**");
        builder.AppendLine();
        builder.AppendLine("## Ranking");
        builder.AppendLine();
        builder.AppendLine("| Rank | Model | Overall | Quality | Speed | Stability |");
        builder.AppendLine("| --- | --- | ---: | ---: | ---: | ---: |");
        foreach (var entry in report.Comparison.Rankings)
        {
            builder.AppendLine($"| {entry.Rank} | {entry.DisplayName} | {entry.OverallScore:0.0} | {entry.QualityScore:0.0} | {entry.SpeedScore:0.0} | {entry.StabilityScore:0.0} |");
        }

        builder.AppendLine();
        builder.AppendLine("## Results");
        builder.AppendLine();
        foreach (var result in report.Run.Results.Take(40))
        {
            builder.AppendLine($"### {result.CaseName} · {result.ModelDisplayName}");
            builder.AppendLine();
            builder.AppendLine($"- Success: `{result.IsSuccess}`");
            builder.AppendLine($"- Overall: `{result.OverallScore:0.0}`");
            builder.AppendLine($"- Duration: `{result.DurationMs} ms`");
            builder.AppendLine();
            builder.AppendLine("```text");
            builder.AppendLine(result.ResponseText);
            builder.AppendLine("```");
            builder.AppendLine();
        }

        return builder.ToString();
    }

    public async Task<string> GetPrintHtmlAsync(Guid userId, Guid runId, CancellationToken cancellationToken)
    {
        var report = await GetReportAsync(userId, runId, cancellationToken);
        var rankingRows = string.Join(Environment.NewLine, report.Comparison.Rankings.Select(entry =>
            $"<tr><td>{entry.Rank}</td><td>{System.Net.WebUtility.HtmlEncode(entry.DisplayName)}</td><td>{entry.OverallScore:0.0}</td><td>{entry.QualityScore:0.0}</td><td>{entry.SpeedScore:0.0}</td><td>{entry.StabilityScore:0.0}</td></tr>"));

        var resultBlocks = string.Join(Environment.NewLine, report.Run.Results.Take(24).Select(result =>
            $"<section class=\"result\"><h3>{System.Net.WebUtility.HtmlEncode(result.CaseName)} · {System.Net.WebUtility.HtmlEncode(result.ModelDisplayName)}</h3><p><strong>Score:</strong> {result.OverallScore:0.0} · <strong>Duration:</strong> {result.DurationMs} ms</p><pre>{System.Net.WebUtility.HtmlEncode(result.ResponseText)}</pre></section>"));

        return $$"""
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <title>{{System.Net.WebUtility.HtmlEncode(report.Run.Name)}}</title>
          <style>
            body { font-family: ui-sans-serif, system-ui, sans-serif; color: #111827; margin: 40px; }
            table { width: 100%; border-collapse: collapse; margin: 24px 0; }
            th, td { border: 1px solid #d1d5db; padding: 8px 10px; text-align: left; }
            th { background: #f3f4f6; }
            pre { white-space: pre-wrap; background: #f9fafb; padding: 12px; border: 1px solid #e5e7eb; }
            .result { margin-top: 24px; page-break-inside: avoid; }
          </style>
        </head>
        <body>
          <h1>{{System.Net.WebUtility.HtmlEncode(report.Run.Name)}}</h1>
          <p>Suite: {{System.Net.WebUtility.HtmlEncode(report.Run.Suite.Name)}} · Status: {{report.Run.Status}}</p>
          <table>
            <thead>
              <tr><th>Rank</th><th>Model</th><th>Overall</th><th>Quality</th><th>Speed</th><th>Stability</th></tr>
            </thead>
            <tbody>
              {{rankingRows}}
            </tbody>
          </table>
          {{resultBlocks}}
        </body>
        </html>
        """;
    }

    private static string EscapeCsv(string value)
    {
        var normalized = value.Replace("\"", "\"\"");
        return $"\"{normalized}\"";
    }
}

public sealed class SystemStatusService(ModelForgeDbContext dbContext, IOptions<ApplicationOptions> applicationOptions) : ISystemStatusService
{
    public async Task<SystemStatusDto> GetStatusAsync(CancellationToken cancellationToken)
    {
        var databaseStatus = await dbContext.Database.CanConnectAsync(cancellationToken) ? "healthy" : "unhealthy";
        var lastWorkerHeartbeat = await dbContext.ApplicationSettings
            .AsNoTracking()
            .Where(x => x.Key == "worker.lastHeartbeat")
            .Select(x => x.Value)
            .SingleOrDefaultAsync(cancellationToken);

        var parsedHeartbeat = DateTimeOffset.TryParse(lastWorkerHeartbeat, out var heartbeat)
            ? heartbeat
            : (DateTimeOffset?)null;

        var workerStatus = parsedHeartbeat.HasValue && parsedHeartbeat.Value > DateTimeOffset.UtcNow.AddMinutes(-2)
            ? "healthy"
            : "waiting";

        var queuedJobs = await dbContext.BenchmarkJobs.CountAsync(x => x.Status == JobStatus.Queued, cancellationToken);
        var runningJobs = await dbContext.BenchmarkJobs.CountAsync(x => x.Status == JobStatus.Running || x.Status == JobStatus.Claimed, cancellationToken);

        return new SystemStatusDto("healthy", databaseStatus, workerStatus, parsedHeartbeat, queuedJobs, runningJobs, applicationOptions.Value.Version);
    }
}

public sealed class RunProgressBroadcastService(
    IServiceProvider serviceProvider,
    IHubContext<RunHub> hubContext,
    IOptions<WorkerOptions> workerOptions,
    ILogger<RunProgressBroadcastService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = serviceProvider.CreateScope();
                var runService = scope.ServiceProvider.GetRequiredService<RunService>();
                var activeRuns = await runService.GetActiveRunIdsAsync(stoppingToken);

                foreach (var runId in activeRuns)
                {
                    var snapshot = await runService.GetRunForBroadcastAsync(runId, stoppingToken);
                    await hubContext.Clients.Group($"run:{runId}")
                        .SendAsync("run.updated", snapshot, stoppingToken);
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Run progress broadcast iteration failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Max(1, workerOptions.Value.PollIntervalSeconds)), stoppingToken);
        }
    }
}
