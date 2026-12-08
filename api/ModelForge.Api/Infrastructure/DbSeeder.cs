using System.Security.Cryptography;
using System.Text;
using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModelForge.Api.Domain;

namespace ModelForge.Api.Infrastructure;

public sealed class DbSeeder(ModelForgeDbContext dbContext, IOptions<ApplicationOptions> applicationOptions)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var options = applicationOptions.Value;
        await EnsureApplicationSettingsAsync(cancellationToken);
        if (!options.SeedDemoData)
        {
            return;
        }

        var demoUser = await EnsureDemoUserAsync(options, cancellationToken);
        var models = await EnsureDemoModelsAsync(demoUser, cancellationToken);
        var suites = await EnsureDemoSuitesAsync(demoUser, cancellationToken);
        await EnsureDemoRunAsync(demoUser, models, suites.First(), cancellationToken);
    }

    private async Task<User> EnsureDemoUserAsync(ApplicationOptions options, CancellationToken cancellationToken)
    {
        var email = options.DemoUserEmail.Trim().ToLowerInvariant();
        var demoUser = await dbContext.Users
            .Include(x => x.Settings)
            .SingleOrDefaultAsync(x => x.Email == email, cancellationToken);

        if (demoUser is not null)
        {
            return demoUser;
        }

        demoUser = new User
        {
            Email = email,
            DisplayName = "ModelForge Demo",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(options.DemoUserPassword),
            Role = "member",
            IsDemo = true,
            Settings = new UserSettings
            {
                Theme = "dark",
                PreferredRankingProfile = "Balanced",
                EnableLocalProviders = true,
                DefaultTemperature = 0.4m,
                DefaultMaxTokens = 768
            }
        };

        dbContext.Users.Add(demoUser);
        await dbContext.SaveChangesAsync(cancellationToken);
        return demoUser;
    }

    private async Task<List<ModelEndpoint>> EnsureDemoModelsAsync(User demoUser, CancellationToken cancellationToken)
    {
        var existing = await dbContext.ModelEndpoints
            .Include(x => x.Secret)
            .Where(x => x.UserId == demoUser.Id)
            .ToListAsync(cancellationToken);

        if (existing.Count >= 4)
        {
            return existing;
        }

        var models = new[]
        {
            new ModelEndpoint
            {
                UserId = demoUser.Id,
                DisplayName = "ModelForge Swift",
                Description = "Fast demo model with concise answers and medium quality.",
                Provider = ModelProvider.Mock,
                ModelName = "ModelForge Swift",
                BaseUrl = "mock://swift",
                TagsJson = JsonColumn.Serialize(new[] { "demo", "fast", "mock" }),
                ContextWindow = 8192,
                SupportsStreaming = true,
                SupportsJsonMode = true,
                MaxOutputTokens = 1024,
                RequestTimeoutSeconds = 30,
                IsEnabled = true,
                IsFavorite = false,
                InputTokenPricePer1k = 0.0002m,
                OutputTokenPricePer1k = 0.0004m,
                ConnectionStatus = ConnectionHealth.Healthy,
                ConnectionMessage = "Internal deterministic mock provider ready.",
                LastConnectionTestAt = DateTimeOffset.UtcNow
            },
            new ModelEndpoint
            {
                UserId = demoUser.Id,
                DisplayName = "ModelForge Balanced",
                Description = "Balanced demo model with strong quality and stability.",
                Provider = ModelProvider.Mock,
                ModelName = "ModelForge Balanced",
                BaseUrl = "mock://balanced",
                TagsJson = JsonColumn.Serialize(new[] { "demo", "balanced", "mock" }),
                ContextWindow = 16384,
                SupportsStreaming = true,
                SupportsJsonMode = true,
                MaxOutputTokens = 2048,
                RequestTimeoutSeconds = 45,
                IsEnabled = true,
                IsFavorite = true,
                InputTokenPricePer1k = 0.0004m,
                OutputTokenPricePer1k = 0.0008m,
                ConnectionStatus = ConnectionHealth.Healthy,
                ConnectionMessage = "Internal deterministic mock provider ready.",
                LastConnectionTestAt = DateTimeOffset.UtcNow
            },
            new ModelEndpoint
            {
                UserId = demoUser.Id,
                DisplayName = "ModelForge Accurate",
                Description = "Slow but high-quality demo model with dependable outputs.",
                Provider = ModelProvider.Mock,
                ModelName = "ModelForge Accurate",
                BaseUrl = "mock://accurate",
                TagsJson = JsonColumn.Serialize(new[] { "demo", "accurate", "mock" }),
                ContextWindow = 32768,
                SupportsStreaming = true,
                SupportsJsonMode = true,
                MaxOutputTokens = 4096,
                RequestTimeoutSeconds = 60,
                IsEnabled = true,
                InputTokenPricePer1k = 0.0006m,
                OutputTokenPricePer1k = 0.0012m,
                ConnectionStatus = ConnectionHealth.Healthy,
                ConnectionMessage = "Internal deterministic mock provider ready.",
                LastConnectionTestAt = DateTimeOffset.UtcNow
            },
            new ModelEndpoint
            {
                UserId = demoUser.Id,
                DisplayName = "ModelForge Experimental",
                Description = "Unstable demo model with occasional errors and malformed JSON.",
                Provider = ModelProvider.Mock,
                ModelName = "ModelForge Experimental",
                BaseUrl = "mock://experimental",
                TagsJson = JsonColumn.Serialize(new[] { "demo", "experimental", "mock" }),
                ContextWindow = 8192,
                SupportsStreaming = true,
                SupportsJsonMode = true,
                MaxOutputTokens = 1024,
                RequestTimeoutSeconds = 35,
                IsEnabled = true,
                InputTokenPricePer1k = 0.0003m,
                OutputTokenPricePer1k = 0.0005m,
                ConnectionStatus = ConnectionHealth.Degraded,
                ConnectionMessage = "Deterministic mock provider intentionally injects instability.",
                LastConnectionTestAt = DateTimeOffset.UtcNow
            }
        };

        dbContext.ModelEndpoints.AddRange(models);
        await dbContext.SaveChangesAsync(cancellationToken);
        return models.ToList();
    }

    private async Task<List<BenchmarkSuite>> EnsureDemoSuitesAsync(User demoUser, CancellationToken cancellationToken)
    {
        var existing = await dbContext.BenchmarkSuites
            .Include(x => x.Cases)
            .Where(x => x.UserId == demoUser.Id)
            .ToListAsync(cancellationToken);

        if (existing.Count >= 3 && existing.Sum(x => x.Cases.Count) >= 30)
        {
            return existing;
        }

        var suites = new[]
        {
            CreateSuite(demoUser.Id, "General Intelligence", "General reasoning, summarization and translation tasks.", "General", BuildGeneralCases()),
            CreateSuite(demoUser.Id, "Coding Challenge", "Programming, debugging and code explanation tasks.", "Code", BuildCodingCases()),
            CreateSuite(demoUser.Id, "Structured Output", "Classification and JSON-heavy extraction tasks.", "Structured", BuildStructuredCases())
        };

        dbContext.BenchmarkSuites.AddRange(suites);
        await dbContext.SaveChangesAsync(cancellationToken);
        return suites.ToList();
    }

    private async Task EnsureApplicationSettingsAsync(CancellationToken cancellationToken)
    {
        await UpsertApplicationSettingAsync("worker.lastHeartbeat", DateTimeOffset.UtcNow.AddMinutes(-5).ToString("O"), "Last recorded worker heartbeat", cancellationToken);
        await UpsertApplicationSettingAsync("security.ssrfNotice", "Custom and OpenAI-compatible endpoints are protected by URL validation. Local/private targets require explicit opt-in.", "SSRF warning", cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureDemoRunAsync(User demoUser, IReadOnlyCollection<ModelEndpoint> models, BenchmarkSuite suite, CancellationToken cancellationToken)
    {
        var hasRun = await dbContext.BenchmarkRuns.AnyAsync(x => x.UserId == demoUser.Id, cancellationToken);
        if (hasRun)
        {
            return;
        }

        var run = new BenchmarkRun
        {
            UserId = demoUser.Id,
            BenchmarkSuiteId = suite.Id,
            Name = "Demo Benchmark · Seeded Portfolio Run",
            Status = RunStatus.Completed,
            StartedAt = DateTimeOffset.UtcNow.AddDays(-1).AddHours(-1),
            CompletedAt = DateTimeOffset.UtcNow.AddDays(-1),
            LastActivityAt = DateTimeOffset.UtcNow.AddDays(-1),
            Temperature = 0.4m,
            TopP = 1m,
            MaxTokens = 768,
            Repetitions = 1,
            RequestTimeoutSeconds = 45,
            UseStreaming = true,
            Parallelism = 2,
            StopSequencesJson = "[]",
            RankingProfile = RankingProfile.Balanced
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

        var startedAt = run.StartedAt ?? DateTimeOffset.UtcNow.AddDays(-1);
        var sequence = 0;
        foreach (var runModel in run.RunModels.OrderBy(x => x.SnapshotDisplayName))
        {
            foreach (var benchmarkCase in suite.Cases.OrderBy(x => x.SortOrder))
            {
                var simulation = Simulate(runModel, benchmarkCase);
                var job = new BenchmarkJob
                {
                    BenchmarkRun = run,
                    BenchmarkRunModel = runModel,
                    BenchmarkCaseId = benchmarkCase.Id,
                    SequenceNumber = sequence++,
                    Status = simulation.Success ? JobStatus.Completed : JobStatus.Failed,
                    AttemptCount = simulation.Success ? 1 : 2,
                    MaxAttempts = 3,
                    AvailableAt = startedAt,
                    ClaimedAt = startedAt.AddMinutes(sequence),
                    StartedAt = startedAt.AddMinutes(sequence),
                    CompletedAt = startedAt.AddMinutes(sequence).AddMilliseconds(simulation.DurationMs),
                    LastHeartbeatAt = startedAt.AddMinutes(sequence).AddMilliseconds(simulation.DurationMs),
                    WorkerId = "demo-seed-worker"
                };

                var providerRequest = new ProviderRequest
                {
                    BenchmarkRun = run,
                    BenchmarkJob = job,
                    ModelEndpointId = runModel.ModelEndpointId,
                    Provider = runModel.Provider.ToString(),
                    EndpointUrl = $"mock://{runModel.ModelName.ToLowerInvariant().Replace(' ', '-')}",
                    RequestBodyRedacted = JsonColumn.Serialize(new { benchmarkCase.SystemPrompt, benchmarkCase.UserPrompt }),
                    ResponseBodySnippet = simulation.ResponseText.Length > 240 ? simulation.ResponseText[..240] : simulation.ResponseText,
                    StatusCode = simulation.HttpStatusCode,
                    ErrorMessage = simulation.ErrorMessage,
                    DurationMs = simulation.DurationMs
                };

                var result = new BenchmarkResult
                {
                    BenchmarkJob = job,
                    BenchmarkRun = run,
                    BenchmarkRunModel = runModel,
                    BenchmarkCaseId = benchmarkCase.Id,
                    ProviderRequest = providerRequest,
                    StartedAt = job.StartedAt ?? startedAt,
                    EndedAt = job.CompletedAt ?? startedAt,
                    DurationMs = simulation.DurationMs,
                    TimeToFirstTokenMs = simulation.TimeToFirstTokenMs,
                    InputTokens = simulation.InputTokens,
                    OutputTokens = simulation.OutputTokens,
                    TotalTokens = simulation.TotalTokens,
                    TokensPerSecond = simulation.TokensPerSecond,
                    TokensEstimated = true,
                    HttpStatusCode = simulation.HttpStatusCode,
                    Provider = runModel.Provider.ToString(),
                    ModelName = runModel.ModelName,
                    ParametersJson = JsonColumn.Serialize(new
                    {
                        run.Temperature,
                        run.TopP,
                        run.MaxTokens,
                        run.UseStreaming
                    }),
                    ResponseText = simulation.ResponseText,
                    ResponseFormat = simulation.ResponseFormat,
                    ErrorMessage = simulation.ErrorMessage,
                    AttemptCount = job.AttemptCount,
                    IsSuccess = simulation.Success,
                    QualityScore = simulation.QualityScore,
                    SpeedScore = simulation.SpeedScore,
                    StabilityScore = simulation.StabilityScore,
                    OverallScore = simulation.OverallScore,
                    Cost = simulation.Cost,
                    EvaluationDetails = simulation.Details.Select(detail => new EvaluationDetail
                    {
                        RuleName = detail.RuleName,
                        Passed = detail.Passed,
                        PointsAwarded = detail.PointsAwarded,
                        PointsDeducted = detail.PointsDeducted,
                        Message = detail.Message,
                        MetadataJson = detail.MetadataJson
                    }).ToList()
                };

                run.Jobs.Add(job);
                run.ProviderRequests.Add(providerRequest);
                run.Results.Add(result);
                job.Result = result;
            }
        }

        run.TotalJobs = run.Jobs.Count;
        run.SuccessfulJobs = run.Jobs.Count(x => x.Status == JobStatus.Completed);
        run.FailedJobs = run.Jobs.Count(x => x.Status == JobStatus.Failed);
        run.CompletedJobs = run.TotalJobs;
        run.EstimatedDurationSeconds = 420;
        run.EstimatedCost = run.Results.Sum(x => x.Cost ?? 0m);

        dbContext.BenchmarkRuns.Add(run);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task UpsertApplicationSettingAsync(string key, string value, string description, CancellationToken cancellationToken)
    {
        var existing = await dbContext.ApplicationSettings.SingleOrDefaultAsync(x => x.Key == key, cancellationToken);
        if (existing is null)
        {
            dbContext.ApplicationSettings.Add(new ApplicationSetting
            {
                Key = key,
                Value = value,
                Description = description
            });
            return;
        }

        existing.Value = value;
        existing.Description = description;
    }

    private static BenchmarkSuite CreateSuite(Guid userId, string name, string description, string category, IReadOnlyCollection<BenchmarkCase> cases)
    {
        return new BenchmarkSuite
        {
            UserId = userId,
            Name = name,
            Description = description,
            Category = category,
            Visibility = SuiteVisibility.Private,
            TagsJson = JsonColumn.Serialize(new[] { "demo", category.ToLowerInvariant() }),
            Cases = cases.ToList()
        };
    }

    private static List<BenchmarkCase> BuildGeneralCases()
    {
        return
        [
            CreateCase("World Capitals", "Knowledge", "Answer with a short sentence.", "What is the capital of Switzerland?", ["Bern"], [], "text", 0),
            CreateCase("Executive Summary", "Summary", "Summarize in two sentences.", "Summarize why deterministic demos matter for developer tools.", ["deterministic", "developer"], [], "text", 1),
            CreateCase("Sentiment", "Sentiment", "Return the sentiment label and one reason.", "The release is polished, reliable and easy to present to clients.", ["positive"], [], "text", 2, EvaluationType.Classification, "positive"),
            CreateCase("Translation", "Translation", "Translate to German.", "Translate: The benchmark completed successfully.", ["Benchmark", "erfolgreich"], [], "text", 3),
            CreateCase("Keyword Recall", "Knowledge", "Mention three relevant phrases.", "Explain what live benchmark progress means.", ["live", "progress", "benchmark"], [], "text", 4),
            CreateCase("Brevity", "Instruction", "Use exactly one sentence.", "Describe a resilient worker queue.", ["worker", "queue"], [], "text", 5),
            CreateCase("Forbidden Word Check", "Instruction", "Avoid the word TODO.", "Explain a production-ready release checklist.", ["release", "checklist"], ["TODO"], "text", 6),
            CreateCase("Fast Answer", "Knowledge", "Keep the reply concise.", "What does TTFT stand for?", ["time", "first", "token"], [], "text", 7),
            CreateCase("Creative Prompt", "Creative", "Write a confident one-paragraph response.", "Pitch a platform called ModelForge to an engineering manager.", ["ModelForge"], [], "text", 8),
            CreateCase("Instruction Following", "Instruction", "Respond with the first item only.", "List three benefits of benchmarks.", ["Repeatable"], ["Second"], "text", 9)
        ];
    }

    private static List<BenchmarkCase> BuildCodingCases()
    {
        return
        [
            CreateCase("TypeScript Function", "Code", "Return a TypeScript function.", "Write a function that formats latency in milliseconds.", ["function", "ms"], [], "code", 0, EvaluationType.Code, expectedCodeElements: ["function", "return"]),
            CreateCase("Bug Fix", "Code", "Explain the bug and provide a fix.", "A retry loop never stops on invalid credentials. Explain the fix.", ["invalid credentials", "retry"], [], "text", 1),
            CreateCase("JSON Parsing", "Code", "Return code and short explanation.", "Generate a helper that safely parses JSON.", ["try", "catch"], [], "code", 2, EvaluationType.Code, expectedCodeElements: ["try", "catch"]),
            CreateCase("Unit Test", "Code", "Write a minimal unit test.", "Create a test for masked API keys.", ["masked", "expect"], [], "code", 3, EvaluationType.Code, expectedCodeElements: ["expect"]),
            CreateCase("Explain SignalR", "Explanation", "Explain for a React team.", "Explain why SignalR helps a live benchmark page.", ["SignalR", "live"], [], "text", 4),
            CreateCase("SQL Queue", "Code", "Mention SKIP LOCKED.", "Sketch a worker query for claiming jobs from Postgres.", ["SKIP LOCKED"], [], "code", 5, EvaluationType.Code, expectedCodeElements: ["SELECT", "SKIP LOCKED"]),
            CreateCase("Validation", "Code", "Mention a schema validator.", "How would you validate a model form?", ["validation", "schema"], [], "text", 6),
            CreateCase("Refactor Prompt", "Code", "Return a concise diff-style explanation.", "Refactor a giant service into focused modules.", ["service", "modules"], [], "text", 7),
            CreateCase("Error Handling", "Code", "Use ProblemDetails in the explanation.", "How should an API surface validation errors?", ["ProblemDetails"], [], "text", 8),
            CreateCase("Performance", "Code", "Mention pagination and indexing.", "How do you keep run listings fast?", ["pagination", "index"], [], "text", 9)
        ];
    }

    private static List<BenchmarkCase> BuildStructuredCases()
    {
        return
        [
            CreateCase("JSON Summary", "Structured", "Return valid JSON with summary and score.", "Provide a short benchmark assessment as JSON.", ["summary"], [], "json", 0, EvaluationType.Json, expectedJsonFields: ["summary", "score"]),
            CreateCase("Entity Extraction", "Structured", "Return JSON with fields model, provider, speed.", "Extract model metadata from: ModelForge Swift is a mock provider with fast latency.", ["model"], [], "json", 1, EvaluationType.Json, expectedJsonFields: ["model", "provider", "speed"]),
            CreateCase("Classification JSON", "Structured", "Return a JSON classification result.", "Classify the release sentiment as positive or negative.", ["classification"], [], "json", 2, EvaluationType.Json, expectedJsonFields: ["classification", "reason"]),
            CreateCase("Strict Keys", "Structured", "Output JSON with exact required keys.", "Generate a deployment checklist JSON.", ["checklist"], [], "json", 3, EvaluationType.Json, expectedJsonFields: ["title", "items"]),
            CreateCase("Schema Match", "Structured", "Use a JSON object.", "Return a system status object.", ["status"], [], "json", 4, EvaluationType.Json, expectedJsonFields: ["api", "database", "worker"]),
            CreateCase("Structured Translation", "Structured", "Translate and keep fields.", "Return JSON with original and german translation.", ["translation"], [], "json", 5, EvaluationType.Json, expectedJsonFields: ["original", "german"]),
            CreateCase("Delimited Output", "Structured", "Return JSON with bullet points.", "Summarize three reasons to benchmark locally.", ["reasons"], [], "json", 6, EvaluationType.Json, expectedJsonFields: ["reasons"]),
            CreateCase("Extraction", "Structured", "Identify tokens and cost.", "Convert this note to JSON: 120 input tokens, 64 output tokens, cost 0.0025.", ["tokens"], [], "json", 7, EvaluationType.Json, expectedJsonFields: ["inputTokens", "outputTokens", "cost"]),
            CreateCase("Instruction JSON", "Structured", "Respond in compact JSON.", "State whether local providers are enabled.", ["enabled"], [], "json", 8, EvaluationType.Json, expectedJsonFields: ["enabled", "note"]),
            CreateCase("Nested JSON", "Structured", "Include nested metrics.", "Return nested benchmark metrics.", ["metrics"], [], "json", 9, EvaluationType.Json, expectedJsonFields: ["metrics", "summary"])
        ];
    }

    private static BenchmarkCase CreateCase(
        string name,
        string category,
        string systemPrompt,
        string userPrompt,
        IReadOnlyCollection<string> expectedKeywords,
        IReadOnlyCollection<string> forbiddenKeywords,
        string format,
        int sortOrder,
        EvaluationType evaluationType = EvaluationType.Keywords,
        string? expectedClassification = null,
        IReadOnlyCollection<string>? expectedJsonFields = null,
        IReadOnlyCollection<string>? expectedCodeElements = null)
    {
        return new BenchmarkCase
        {
            Name = name,
            Description = $"{name} demo benchmark case",
            Category = category,
            SystemPrompt = systemPrompt,
            UserPrompt = userPrompt,
            ExpectedKeywordsJson = JsonColumn.Serialize(expectedKeywords),
            ForbiddenKeywordsJson = JsonColumn.Serialize(forbiddenKeywords),
            ExpectedResponseFormat = format,
            ExpectedJsonFieldsJson = JsonColumn.Serialize(expectedJsonFields ?? Array.Empty<string>()),
            JsonSchema = string.Empty,
            MinimumLength = 20,
            MaximumLength = 1200,
            MaxDurationMs = 12000,
            Weight = 1m,
            EvaluationType = evaluationType,
            ExpectedClassification = expectedClassification,
            ExpectedCodeElementsJson = JsonColumn.Serialize(expectedCodeElements ?? Array.Empty<string>()),
            SortOrder = sortOrder,
            IsEnabled = true
        };
    }

    private static SimulatedResult Simulate(BenchmarkRunModel model, BenchmarkCase benchmarkCase)
    {
        var seed = DeterministicSeed(model.ModelName, benchmarkCase.Name, benchmarkCase.UserPrompt);
        var random = new Random(seed);

        var profile = model.ModelName switch
        {
            "ModelForge Swift" => new DemoProfile(420, 110, 0.69m, 0.88m, 0.02m, 0.02m),
            "ModelForge Accurate" => new DemoProfile(1700, 540, 0.95m, 0.94m, 0.005m, 0.005m),
            "ModelForge Experimental" => new DemoProfile(1180, 330, 0.74m, 0.62m, 0.16m, 0.22m),
            _ => new DemoProfile(830, 210, 0.85m, 0.97m, 0.01m, 0.01m)
        };

        var fail = random.NextDouble() < (double)profile.FailureRate;
        var invalidJson = benchmarkCase.ExpectedResponseFormat == "json" && random.NextDouble() < (double)profile.InvalidJsonRate;
        var responseText = fail ? string.Empty : BuildResponse(model.ModelName, benchmarkCase, profile.Quality, invalidJson);
        var durationMs = profile.BaseLatencyMs + random.Next(0, 260) + (int)((1m - profile.Quality) * 880m);
        var ttft = profile.BaseTtftMs + random.Next(0, 90);
        var inputTokens = Math.Max(24, benchmarkCase.UserPrompt.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length * 2);
        var outputTokens = Math.Max(16, responseText.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
        var totalTokens = inputTokens + outputTokens;
        var tokensPerSecond = durationMs == 0 ? 0 : decimal.Round(outputTokens / (durationMs / 1000m), 2);
        var success = !fail;
        var httpStatusCode = success ? 200 : 502;
        var errorMessage = success ? null : "Simulated upstream error";

        var details = Evaluate(benchmarkCase, responseText, success, durationMs, invalidJson);
        var qualityScore = decimal.Round(Math.Clamp(details.Sum(x => x.PointsAwarded) - details.Sum(x => x.PointsDeducted), 0m, 100m), 2);
        var speedScore = decimal.Round(Math.Clamp(100m - (durationMs / (decimal)Math.Max(benchmarkCase.MaxDurationMs, 1)) * 45m, 0m, 100m), 2);
        var stabilityScore = success
            ? decimal.Round(Math.Clamp(profile.Stability * 100m - (invalidJson ? 18m : 0m), 0m, 100m), 2)
            : decimal.Round(profile.Stability * 32m, 2);
        var overallScore = decimal.Round(qualityScore * 0.5m + speedScore * 0.2m + stabilityScore * 0.3m, 2);
        var cost = decimal.Round(((model.InputTokenPricePer1k ?? 0m) * inputTokens + (model.OutputTokenPricePer1k ?? 0m) * outputTokens) / 1000m, 4);

        return new SimulatedResult(
            success,
            responseText,
            benchmarkCase.ExpectedResponseFormat,
            durationMs,
            ttft,
            inputTokens,
            outputTokens,
            totalTokens,
            tokensPerSecond,
            httpStatusCode,
            errorMessage,
            qualityScore,
            speedScore,
            stabilityScore,
            overallScore,
            cost,
            details);
    }

    private static List<SimulatedEvaluationDetail> Evaluate(BenchmarkCase benchmarkCase, string responseText, bool success, int durationMs, bool invalidJson)
    {
        var details = new List<SimulatedEvaluationDetail>();
        var expectedKeywords = JsonColumn.DeserializeStringArray(benchmarkCase.ExpectedKeywordsJson);
        var forbiddenKeywords = JsonColumn.DeserializeStringArray(benchmarkCase.ForbiddenKeywordsJson);
        var expectedFields = JsonColumn.DeserializeStringArray(benchmarkCase.ExpectedJsonFieldsJson);
        var codeElements = JsonColumn.DeserializeStringArray(benchmarkCase.ExpectedCodeElementsJson);

        var lowerResponse = responseText.ToLowerInvariant();
        details.Add(new SimulatedEvaluationDetail(
            "response_not_empty",
            !string.IsNullOrWhiteSpace(responseText),
            !string.IsNullOrWhiteSpace(responseText) ? 18m : 0m,
            !string.IsNullOrWhiteSpace(responseText) ? 0m : 18m,
            success ? "Response contains content." : "Provider returned no content.",
            "{}"));

        foreach (var keyword in expectedKeywords)
        {
            var passed = lowerResponse.Contains(keyword.ToLowerInvariant());
            details.Add(new SimulatedEvaluationDetail(
                $"keyword:{keyword}",
                passed,
                passed ? 8m : 0m,
                passed ? 0m : 8m,
                passed ? $"Expected keyword '{keyword}' found." : $"Expected keyword '{keyword}' missing.",
                "{}"));
        }

        foreach (var forbidden in forbiddenKeywords)
        {
            var passed = !lowerResponse.Contains(forbidden.ToLowerInvariant());
            details.Add(new SimulatedEvaluationDetail(
                $"forbidden:{forbidden}",
                passed,
                passed ? 5m : 0m,
                passed ? 0m : 5m,
                passed ? $"Forbidden keyword '{forbidden}' absent." : $"Forbidden keyword '{forbidden}' detected.",
                "{}"));
        }

        if (benchmarkCase.ExpectedResponseFormat == "json")
        {
            System.Text.Json.JsonDocument? document = null;
            var validJson = !invalidJson && TryParseJson(responseText, out document);
            details.Add(new SimulatedEvaluationDetail(
                "valid_json",
                validJson,
                validJson ? 18m : 0m,
                validJson ? 0m : 18m,
                validJson ? "Response is valid JSON." : "Response is not valid JSON.",
                "{}"));

            if (validJson && document is not null)
            {
                foreach (var field in expectedFields)
                {
                    var passed = document.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object &&
                                 document.RootElement.TryGetProperty(field, out _);
                    details.Add(new SimulatedEvaluationDetail(
                        $"json_field:{field}",
                        passed,
                        passed ? 6m : 0m,
                        passed ? 0m : 6m,
                        passed ? $"Field '{field}' present." : $"Field '{field}' missing.",
                        "{}"));
                }
            }
        }

        foreach (var codeElement in codeElements)
        {
            var passed = lowerResponse.Contains(codeElement.ToLowerInvariant());
            details.Add(new SimulatedEvaluationDetail(
                $"code:{codeElement}",
                passed,
                passed ? 5m : 0m,
                passed ? 0m : 5m,
                passed ? $"Code element '{codeElement}' found." : $"Code element '{codeElement}' missing.",
                "{}"));
        }

        var withinLength = responseText.Length >= (benchmarkCase.MinimumLength ?? 0) &&
                           responseText.Length <= (benchmarkCase.MaximumLength ?? int.MaxValue);
        details.Add(new SimulatedEvaluationDetail(
            "length_range",
            withinLength,
            withinLength ? 8m : 0m,
            withinLength ? 0m : 8m,
            withinLength ? "Response length is within range." : "Response length is outside the configured bounds.",
            "{}"));

        var withinTime = durationMs <= benchmarkCase.MaxDurationMs;
        details.Add(new SimulatedEvaluationDetail(
            "duration_limit",
            withinTime,
            withinTime ? 12m : 0m,
            withinTime ? 0m : 12m,
            withinTime ? "Execution completed within the allowed duration." : "Execution exceeded the allowed duration.",
            "{}"));

        if (!string.IsNullOrWhiteSpace(benchmarkCase.ExpectedClassification))
        {
            var passed = lowerResponse.Contains(benchmarkCase.ExpectedClassification.ToLowerInvariant());
            details.Add(new SimulatedEvaluationDetail(
                "classification_match",
                passed,
                passed ? 10m : 0m,
                passed ? 0m : 10m,
                passed ? "Expected class found." : "Expected class not found.",
                "{}"));
        }

        details.Add(new SimulatedEvaluationDetail(
            "provider_success",
            success,
            success ? 10m : 0m,
            success ? 0m : 20m,
            success ? "Provider call succeeded." : "Provider call failed.",
            "{}"));

        return details;
    }

    private static string BuildResponse(string modelName, BenchmarkCase benchmarkCase, decimal quality, bool invalidJson)
    {
        if (benchmarkCase.ExpectedResponseFormat == "json")
        {
            if (invalidJson)
            {
                return "{\"summary\":\"partial\",\"score\":";
            }

            var fields = JsonColumn.DeserializeStringArray(benchmarkCase.ExpectedJsonFieldsJson);
            var payload = new Dictionary<string, object?>();
            foreach (var field in fields)
            {
                payload[field] = field switch
                {
                    "score" => quality > 0.85m ? 92 : 74,
                    "confidence" => 0.81,
                    "enabled" => true,
                    "items" => new[] { "prepare images", "apply migrations", "run health checks" },
                    "metrics" => new { latencyMs = 820, ttftMs = 210, tokensPerSecond = 46.5 },
                    _ => $"{field} generated by {modelName}"
                };
            }

            if (payload.Count == 0)
            {
                payload["summary"] = $"Structured output from {modelName}";
            }

            return System.Text.Json.JsonSerializer.Serialize(payload, JsonDefaults.Options);
        }

        if (benchmarkCase.ExpectedResponseFormat == "code")
        {
            return """
                ```ts
                export function formatLatency(milliseconds: number) {
                  return `${milliseconds} ms`;
                }
                ```
                The function keeps the formatting deterministic and easy to test.
                """;
        }

        if (!string.IsNullOrWhiteSpace(benchmarkCase.ExpectedClassification))
        {
            return $"Classification: {benchmarkCase.ExpectedClassification}\nReason: The input matches the expected benchmark tone.";
        }

        var keywords = JsonColumn.DeserializeStringArray(benchmarkCase.ExpectedKeywordsJson);
        var keywordText = keywords.Count > 0 ? $" It explicitly references {string.Join(", ", keywords)}." : string.Empty;
        var qualityHint = quality > 0.9m ? "The answer is detailed and precise." : quality > 0.8m ? "The answer is balanced and clear." : "The answer is concise and utilitarian.";
        return $"{qualityHint} {keywordText} Generated by {modelName} for the prompt: {benchmarkCase.UserPrompt}";
    }

    private static bool TryParseJson(string content, out System.Text.Json.JsonDocument? document)
    {
        try
        {
            document = System.Text.Json.JsonDocument.Parse(content);
            return true;
        }
        catch (System.Text.Json.JsonException)
        {
            document = null;
            return false;
        }
    }

    private static int DeterministicSeed(params string[] values)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', values)));
        return Math.Abs(BitConverter.ToInt32(bytes, 0));
    }

    private sealed record DemoProfile(int BaseLatencyMs, int BaseTtftMs, decimal Quality, decimal Stability, decimal FailureRate, decimal InvalidJsonRate);
    private sealed record SimulatedEvaluationDetail(string RuleName, bool Passed, decimal PointsAwarded, decimal PointsDeducted, string Message, string MetadataJson);
    private sealed record SimulatedResult(
        bool Success,
        string ResponseText,
        string ResponseFormat,
        int DurationMs,
        int TimeToFirstTokenMs,
        int InputTokens,
        int OutputTokens,
        int TotalTokens,
        decimal TokensPerSecond,
        int HttpStatusCode,
        string? ErrorMessage,
        decimal QualityScore,
        decimal SpeedScore,
        decimal StabilityScore,
        decimal OverallScore,
        decimal Cost,
        IReadOnlyCollection<SimulatedEvaluationDetail> Details);
}
