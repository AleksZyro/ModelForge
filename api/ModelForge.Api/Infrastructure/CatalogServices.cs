using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ModelForge.Api.Contracts;
using ModelForge.Api.Domain;

namespace ModelForge.Api.Infrastructure;

public interface IModelCatalogService
{
    Task<PagedResponse<ModelEndpointDto>> GetModelsAsync(Guid userId, QueryParameters query, CancellationToken cancellationToken);
    Task<ModelEndpointDto> GetModelAsync(Guid userId, Guid modelId, CancellationToken cancellationToken);
    Task<ModelEndpointDto> CreateModelAsync(Guid userId, UpsertModelRequest request, CancellationToken cancellationToken);
    Task<ModelEndpointDto> UpdateModelAsync(Guid userId, Guid modelId, UpsertModelRequest request, CancellationToken cancellationToken);
    Task DeleteModelAsync(Guid userId, Guid modelId, CancellationToken cancellationToken);
    Task<ModelEndpointDto> DuplicateModelAsync(Guid userId, Guid modelId, CancellationToken cancellationToken);
    Task<ModelConnectionResultDto> TestConnectionAsync(Guid userId, Guid modelId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<string>> GetAvailableModelsAsync(Guid userId, Guid modelId, CancellationToken cancellationToken);
    Task<ModelEndpoint> GetOwnedEntityAsync(Guid userId, Guid modelId, CancellationToken cancellationToken);
}

public interface IBenchmarkSuiteService
{
    Task<PagedResponse<BenchmarkSuiteDto>> GetSuitesAsync(Guid userId, QueryParameters query, CancellationToken cancellationToken);
    Task<BenchmarkSuiteDto> GetSuiteAsync(Guid userId, Guid suiteId, CancellationToken cancellationToken);
    Task<BenchmarkSuiteDto> CreateSuiteAsync(Guid userId, UpsertSuiteRequest request, CancellationToken cancellationToken);
    Task<BenchmarkSuiteDto> UpdateSuiteAsync(Guid userId, Guid suiteId, UpsertSuiteRequest request, CancellationToken cancellationToken);
    Task DeleteSuiteAsync(Guid userId, Guid suiteId, CancellationToken cancellationToken);
    Task<BenchmarkSuiteDto> DuplicateSuiteAsync(Guid userId, Guid suiteId, CancellationToken cancellationToken);
    Task<BenchmarkCaseDto> AddCaseAsync(Guid userId, Guid suiteId, UpsertBenchmarkCaseRequest request, CancellationToken cancellationToken);
    Task<BenchmarkCaseDto> UpdateCaseAsync(Guid userId, Guid caseId, UpsertBenchmarkCaseRequest request, CancellationToken cancellationToken);
    Task DeleteCaseAsync(Guid userId, Guid caseId, CancellationToken cancellationToken);
    Task ReorderCasesAsync(Guid userId, Guid suiteId, ReorderCasesRequest request, CancellationToken cancellationToken);
    Task<string> ExportSuiteJsonAsync(Guid userId, Guid suiteId, CancellationToken cancellationToken);
    Task<BenchmarkSuiteDto> ImportSuiteAsync(Guid userId, ImportSuiteRequest request, CancellationToken cancellationToken);
    Task<BenchmarkSuite> GetOwnedEntityAsync(Guid userId, Guid suiteId, CancellationToken cancellationToken);
}

public sealed record CompletionRequestEnvelope(
    string SystemPrompt,
    string Prompt,
    decimal Temperature,
    int MaxTokens,
    bool Stream);

public sealed record CompletionExecutionResult(
    bool Success,
    string ResponseText,
    string ResponseFormat,
    int DurationMs,
    int TimeToFirstTokenMs,
    int OutputTokens,
    bool TokensEstimated,
    string? ErrorMessage);

public interface IProviderGateway
{
    Task<ModelConnectionResultDto> TestConnectionAsync(ModelEndpoint endpoint, string? decryptedApiKey, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<string>> GetAvailableModelsAsync(ModelEndpoint endpoint, string? decryptedApiKey, CancellationToken cancellationToken);
    Task<CompletionExecutionResult> CompleteAsync(ModelEndpoint endpoint, string? decryptedApiKey, CompletionRequestEnvelope request, CancellationToken cancellationToken);
}

public sealed class ModelCatalogService(
    ModelForgeDbContext dbContext,
    IEncryptionService encryptionService,
    IProviderGateway providerGateway,
    IOptions<ApplicationOptions> applicationOptions) : IModelCatalogService
{
    public async Task<PagedResponse<ModelEndpointDto>> GetModelsAsync(Guid userId, QueryParameters query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var source = dbContext.ModelEndpoints
            .AsNoTracking()
            .Include(x => x.Secret)
            .Where(x => x.UserId == userId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLowerInvariant();
            source = source.Where(x =>
                x.DisplayName.ToLower().Contains(search) ||
                x.ModelName.ToLower().Contains(search) ||
                x.Description.ToLower().Contains(search));
        }

        if (query.IncludeDisabled is not true)
        {
            source = source.Where(x => x.IsEnabled);
        }

        var totalCount = await source.CountAsync(cancellationToken);
        List<ModelEndpoint> items;
        if (IsSqliteProvider() &&
            !string.Equals(query.SortBy, "name", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(query.SortBy, "provider", StringComparison.OrdinalIgnoreCase))
        {
            items = (await source.ToListAsync(cancellationToken))
                .OrderByDescending(x => x.UpdatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();
        }
        else
        {
            source = query.SortBy?.ToLowerInvariant() switch
            {
                "name" => query.SortDirection == "asc" ? source.OrderBy(x => x.DisplayName) : source.OrderByDescending(x => x.DisplayName),
                "provider" => query.SortDirection == "asc" ? source.OrderBy(x => x.Provider) : source.OrderByDescending(x => x.Provider),
                _ => source.OrderByDescending(x => x.UpdatedAt)
            };

            items = await source.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        }

        return new PagedResponse<ModelEndpointDto>(items.Select(MapModel).ToArray(), page, pageSize, totalCount);
    }

    public async Task<ModelEndpointDto> GetModelAsync(Guid userId, Guid modelId, CancellationToken cancellationToken)
    {
        var entity = await GetOwnedEntityAsync(userId, modelId, cancellationToken);
        return MapModel(entity);
    }

    public async Task<ModelEndpointDto> CreateModelAsync(Guid userId, UpsertModelRequest request, CancellationToken cancellationToken)
    {
        await EnsureEndpointAllowedAsync(userId, request.Provider, request.BaseUrl, cancellationToken);

        var entity = new ModelEndpoint
        {
            UserId = userId,
            DisplayName = request.DisplayName.Trim(),
            Description = request.Description.Trim(),
            Provider = request.Provider,
            ModelName = request.ModelName.Trim(),
            BaseUrl = request.BaseUrl.Trim(),
            TagsJson = JsonColumn.Serialize(NormalizeTags(request.Tags)),
            ContextWindow = request.ContextWindow,
            SupportsStreaming = request.SupportsStreaming,
            SupportsJsonMode = request.SupportsJsonMode,
            MaxOutputTokens = request.MaxOutputTokens,
            RequestTimeoutSeconds = request.RequestTimeoutSeconds,
            IsEnabled = request.IsEnabled,
            IsFavorite = request.IsFavorite,
            InputTokenPricePer1k = request.InputTokenPricePer1k,
            OutputTokenPricePer1k = request.OutputTokenPricePer1k
        };

        if (!string.IsNullOrWhiteSpace(request.ApiKey))
        {
            entity.Secret = new ModelEndpointSecret
            {
                EncryptedApiKey = encryptionService.Encrypt(request.ApiKey.Trim()),
                MaskedApiKey = MaskApiKey(request.ApiKey.Trim())
            };
        }

        dbContext.ModelEndpoints.Add(entity);
        await SyncTagsAsync(userId, entity, NormalizeTags(request.Tags), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapModel(entity);
    }

    public async Task<ModelEndpointDto> UpdateModelAsync(Guid userId, Guid modelId, UpsertModelRequest request, CancellationToken cancellationToken)
    {
        await EnsureEndpointAllowedAsync(userId, request.Provider, request.BaseUrl, cancellationToken);
        var entity = await GetOwnedEntityAsync(userId, modelId, cancellationToken);

        entity.DisplayName = request.DisplayName.Trim();
        entity.Description = request.Description.Trim();
        entity.Provider = request.Provider;
        entity.ModelName = request.ModelName.Trim();
        entity.BaseUrl = request.BaseUrl.Trim();
        entity.TagsJson = JsonColumn.Serialize(NormalizeTags(request.Tags));
        entity.ContextWindow = request.ContextWindow;
        entity.SupportsStreaming = request.SupportsStreaming;
        entity.SupportsJsonMode = request.SupportsJsonMode;
        entity.MaxOutputTokens = request.MaxOutputTokens;
        entity.RequestTimeoutSeconds = request.RequestTimeoutSeconds;
        entity.IsEnabled = request.IsEnabled;
        entity.IsFavorite = request.IsFavorite;
        entity.InputTokenPricePer1k = request.InputTokenPricePer1k;
        entity.OutputTokenPricePer1k = request.OutputTokenPricePer1k;

        if (!string.IsNullOrWhiteSpace(request.ApiKey))
        {
            entity.Secret ??= new ModelEndpointSecret { ModelEndpointId = entity.Id };
            entity.Secret.EncryptedApiKey = encryptionService.Encrypt(request.ApiKey.Trim());
            entity.Secret.MaskedApiKey = MaskApiKey(request.ApiKey.Trim());
        }

        await SyncTagsAsync(userId, entity, NormalizeTags(request.Tags), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapModel(entity);
    }

    public async Task DeleteModelAsync(Guid userId, Guid modelId, CancellationToken cancellationToken)
    {
        var entity = await GetOwnedEntityAsync(userId, modelId, cancellationToken);
        dbContext.ModelEndpoints.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<ModelEndpointDto> DuplicateModelAsync(Guid userId, Guid modelId, CancellationToken cancellationToken)
    {
        var entity = await GetOwnedEntityAsync(userId, modelId, cancellationToken);
        var duplicate = new ModelEndpoint
        {
            UserId = userId,
            DisplayName = $"{entity.DisplayName} Copy",
            Description = entity.Description,
            Provider = entity.Provider,
            ModelName = entity.ModelName,
            BaseUrl = entity.BaseUrl,
            TagsJson = entity.TagsJson,
            ContextWindow = entity.ContextWindow,
            SupportsStreaming = entity.SupportsStreaming,
            SupportsJsonMode = entity.SupportsJsonMode,
            MaxOutputTokens = entity.MaxOutputTokens,
            RequestTimeoutSeconds = entity.RequestTimeoutSeconds,
            IsEnabled = entity.IsEnabled,
            IsFavorite = false,
            InputTokenPricePer1k = entity.InputTokenPricePer1k,
            OutputTokenPricePer1k = entity.OutputTokenPricePer1k,
            ConnectionStatus = ConnectionHealth.Unknown
        };

        if (entity.Secret is not null)
        {
            duplicate.Secret = new ModelEndpointSecret
            {
                EncryptedApiKey = entity.Secret.EncryptedApiKey,
                MaskedApiKey = entity.Secret.MaskedApiKey
            };
        }

        dbContext.ModelEndpoints.Add(duplicate);
        await SyncTagsAsync(userId, duplicate, JsonColumn.DeserializeStringArray(entity.TagsJson), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapModel(duplicate);
    }

    public async Task<ModelConnectionResultDto> TestConnectionAsync(Guid userId, Guid modelId, CancellationToken cancellationToken)
    {
        var entity = await GetOwnedEntityAsync(userId, modelId, cancellationToken);
        var decryptedApiKey = entity.Secret is null ? null : encryptionService.Decrypt(entity.Secret.EncryptedApiKey);
        var result = await providerGateway.TestConnectionAsync(entity, decryptedApiKey, cancellationToken);
        entity.LastConnectionTestAt = DateTimeOffset.UtcNow;
        entity.ConnectionStatus = result.Status;
        entity.ConnectionMessage = result.Message;
        await dbContext.SaveChangesAsync(cancellationToken);
        return result;
    }

    public async Task<IReadOnlyCollection<string>> GetAvailableModelsAsync(Guid userId, Guid modelId, CancellationToken cancellationToken)
    {
        var entity = await GetOwnedEntityAsync(userId, modelId, cancellationToken);
        var decryptedApiKey = entity.Secret is null ? null : encryptionService.Decrypt(entity.Secret.EncryptedApiKey);
        return await providerGateway.GetAvailableModelsAsync(entity, decryptedApiKey, cancellationToken);
    }

    public Task<ModelEndpoint> GetOwnedEntityAsync(Guid userId, Guid modelId, CancellationToken cancellationToken)
    {
        return dbContext.ModelEndpoints
            .Include(x => x.Secret)
            .Include(x => x.ModelEndpointTags)
            .ThenInclude(x => x.Tag)
            .SingleOrDefaultAsync(x => x.Id == modelId && x.UserId == userId, cancellationToken)
            .ContinueWith(task => task.Result ?? throw new ApiException(StatusCodes.Status404NotFound, "Model not found", "The requested model could not be found."), cancellationToken);
    }

    private async Task SyncTagsAsync(Guid userId, ModelEndpoint model, IReadOnlyCollection<string> tags, CancellationToken cancellationToken)
    {
        var existingTags = await dbContext.Tags.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        model.ModelEndpointTags.Clear();

        foreach (var tagValue in tags)
        {
            var slug = ToSlug(tagValue);
            var tag = existingTags.SingleOrDefault(x => x.Slug == slug);
            if (tag is null)
            {
                tag = new Tag { UserId = userId, Name = tagValue, Slug = slug };
                existingTags.Add(tag);
            }

            model.ModelEndpointTags.Add(new ModelEndpointTag { ModelEndpoint = model, Tag = tag });
        }
    }

    private async Task EnsureEndpointAllowedAsync(Guid userId, ModelProvider provider, string baseUrl, CancellationToken cancellationToken)
    {
        if (provider == ModelProvider.Mock)
        {
            return;
        }

        if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "Invalid endpoint URL", "The model endpoint URL is invalid.");
        }

        if (uri.Scheme is not ("http" or "https"))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "Invalid endpoint URL", "Only HTTP and HTTPS model endpoints are supported.");
        }

        var userSettings = await dbContext.UserSettings.SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);
        var localAllowed = applicationOptions.Value.EnableLocalProviders && (userSettings?.EnableLocalProviders ?? true);
        if (localAllowed)
        {
            return;
        }

        if (IsLocalAddress(uri))
        {
            throw new ApiException(
                StatusCodes.Status400BadRequest,
                "Local endpoints disabled",
                "This endpoint resolves to a local or private network target. Enable local providers explicitly before using it.");
        }
    }

    private static bool IsLocalAddress(Uri uri)
    {
        if (uri.IsLoopback)
        {
            return true;
        }

        if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.Equals("host.docker.internal", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IPAddress.TryParse(uri.Host, out var address))
        {
            var bytes = address.GetAddressBytes();
            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                return bytes[0] == 10 ||
                       (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                       (bytes[0] == 192 && bytes[1] == 168) ||
                       bytes[0] == 127;
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                return address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast;
            }
        }

        return uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase);
    }

    private static IReadOnlyCollection<string> NormalizeTags(IEnumerable<string> tags)
    {
        return tags
            .Select(tag => tag.Trim())
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string ToSlug(string value)
    {
        var chars = value.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
        return string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string MaskApiKey(string apiKey)
    {
        if (apiKey.Length <= 4)
        {
            return "••••";
        }

        return $"{apiKey[..Math.Min(3, apiKey.Length)]}••••••••••••{apiKey[^4..]}";
    }

    private bool IsSqliteProvider()
    {
        return string.Equals(dbContext.Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal);
    }

    private static ModelEndpointDto MapModel(ModelEndpoint entity)
    {
        return new ModelEndpointDto(
            entity.Id,
            entity.DisplayName,
            entity.Description,
            entity.Provider,
            entity.ModelName,
            entity.BaseUrl,
            JsonColumn.DeserializeStringArray(entity.TagsJson),
            entity.ContextWindow,
            entity.SupportsStreaming,
            entity.SupportsJsonMode,
            entity.MaxOutputTokens,
            entity.RequestTimeoutSeconds,
            entity.IsEnabled,
            entity.IsFavorite,
            entity.InputTokenPricePer1k,
            entity.OutputTokenPricePer1k,
            entity.LastConnectionTestAt,
            entity.ConnectionStatus,
            entity.ConnectionMessage,
            entity.Secret?.MaskedApiKey,
            entity.CreatedAt,
            entity.UpdatedAt);
    }
}

public sealed class BenchmarkSuiteService(ModelForgeDbContext dbContext) : IBenchmarkSuiteService
{
    public async Task<PagedResponse<BenchmarkSuiteDto>> GetSuitesAsync(Guid userId, QueryParameters query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var source = dbContext.BenchmarkSuites
            .AsNoTracking()
            .Include(x => x.User)
            .ThenInclude(x => x.Settings)
            .Include(x => x.Cases)
            .Where(x => x.UserId == userId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLowerInvariant();
            source = source.Where(x =>
                x.Name.ToLower().Contains(search) ||
                x.Category.ToLower().Contains(search) ||
                x.Description.ToLower().Contains(search));
        }

        var totalCount = await source.CountAsync(cancellationToken);
        List<BenchmarkSuite> items;
        if (IsSqliteProvider() && !string.Equals(query.SortBy, "name", StringComparison.OrdinalIgnoreCase))
        {
            items = (await source.ToListAsync(cancellationToken))
                .OrderByDescending(x => x.UpdatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();
        }
        else
        {
            source = query.SortBy?.ToLowerInvariant() switch
            {
                "name" => query.SortDirection == "asc" ? source.OrderBy(x => x.Name) : source.OrderByDescending(x => x.Name),
                _ => source.OrderByDescending(x => x.UpdatedAt)
            };

            items = await source.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        }

        return new PagedResponse<BenchmarkSuiteDto>(items.Select(MapSuiteSummary).ToArray(), page, pageSize, totalCount);
    }

    public async Task<BenchmarkSuiteDto> GetSuiteAsync(Guid userId, Guid suiteId, CancellationToken cancellationToken)
    {
        var suite = await GetOwnedEntityAsync(userId, suiteId, cancellationToken);
        return MapSuiteDetail(suite);
    }

    public async Task<BenchmarkSuiteDto> CreateSuiteAsync(Guid userId, UpsertSuiteRequest request, CancellationToken cancellationToken)
    {
        var suite = new BenchmarkSuite
        {
            UserId = userId,
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            Category = request.Category.Trim(),
            Visibility = request.Visibility,
            TagsJson = JsonColumn.Serialize(request.Tags)
        };

        dbContext.BenchmarkSuites.Add(suite);
        await SyncSuiteTagsAsync(userId, suite, request.Tags, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        suite = await GetOwnedEntityAsync(userId, suite.Id, cancellationToken);
        return MapSuiteDetail(suite);
    }

    public async Task<BenchmarkSuiteDto> UpdateSuiteAsync(Guid userId, Guid suiteId, UpsertSuiteRequest request, CancellationToken cancellationToken)
    {
        var suite = await GetOwnedEntityAsync(userId, suiteId, cancellationToken);
        suite.Name = request.Name.Trim();
        suite.Description = request.Description.Trim();
        suite.Category = request.Category.Trim();
        suite.Visibility = request.Visibility;
        suite.TagsJson = JsonColumn.Serialize(request.Tags);

        await SyncSuiteTagsAsync(userId, suite, request.Tags, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapSuiteDetail(suite);
    }

    public async Task DeleteSuiteAsync(Guid userId, Guid suiteId, CancellationToken cancellationToken)
    {
        var suite = await GetOwnedEntityAsync(userId, suiteId, cancellationToken);
        dbContext.BenchmarkSuites.Remove(suite);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<BenchmarkSuiteDto> DuplicateSuiteAsync(Guid userId, Guid suiteId, CancellationToken cancellationToken)
    {
        var original = await GetOwnedEntityAsync(userId, suiteId, cancellationToken);
        var duplicate = new BenchmarkSuite
        {
            UserId = userId,
            Name = $"{original.Name} Copy",
            Description = original.Description,
            Category = original.Category,
            Visibility = original.Visibility,
            TagsJson = original.TagsJson,
            Cases = original.Cases
                .OrderBy(x => x.SortOrder)
                .Select(caseEntity => new BenchmarkCase
                {
                    Name = caseEntity.Name,
                    Description = caseEntity.Description,
                    Category = caseEntity.Category,
                    SystemPrompt = caseEntity.SystemPrompt,
                    UserPrompt = caseEntity.UserPrompt,
                    ExpectedKeywordsJson = caseEntity.ExpectedKeywordsJson,
                    ForbiddenKeywordsJson = caseEntity.ForbiddenKeywordsJson,
                    ExpectedResponseFormat = caseEntity.ExpectedResponseFormat,
                    ExpectedJsonFieldsJson = caseEntity.ExpectedJsonFieldsJson,
                    JsonSchema = caseEntity.JsonSchema,
                    MinimumLength = caseEntity.MinimumLength,
                    MaximumLength = caseEntity.MaximumLength,
                    MaxDurationMs = caseEntity.MaxDurationMs,
                    Weight = caseEntity.Weight,
                    EvaluationType = caseEntity.EvaluationType,
                    ExpectedClassification = caseEntity.ExpectedClassification,
                    ExpectedCodeElementsJson = caseEntity.ExpectedCodeElementsJson,
                    SortOrder = caseEntity.SortOrder,
                    IsEnabled = caseEntity.IsEnabled
                }).ToList()
        };

        dbContext.BenchmarkSuites.Add(duplicate);
        await SyncSuiteTagsAsync(userId, duplicate, JsonColumn.DeserializeStringArray(original.TagsJson), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        duplicate = await GetOwnedEntityAsync(userId, duplicate.Id, cancellationToken);
        return MapSuiteDetail(duplicate);
    }

    public async Task<BenchmarkCaseDto> AddCaseAsync(Guid userId, Guid suiteId, UpsertBenchmarkCaseRequest request, CancellationToken cancellationToken)
    {
        var suite = await GetOwnedEntityAsync(userId, suiteId, cancellationToken);
        var benchmarkCase = CreateCaseEntity(request);
        suite.Cases.Add(benchmarkCase);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapCase(benchmarkCase);
    }

    public async Task<BenchmarkCaseDto> UpdateCaseAsync(Guid userId, Guid caseId, UpsertBenchmarkCaseRequest request, CancellationToken cancellationToken)
    {
        var benchmarkCase = await dbContext.BenchmarkCases
            .Include(x => x.BenchmarkSuite)
            .ThenInclude(x => x.User)
            .SingleOrDefaultAsync(x => x.Id == caseId && x.BenchmarkSuite.UserId == userId, cancellationToken)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "Benchmark case not found", "The requested benchmark case could not be found.");

        ApplyCaseRequest(benchmarkCase, request);
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapCase(benchmarkCase);
    }

    public async Task DeleteCaseAsync(Guid userId, Guid caseId, CancellationToken cancellationToken)
    {
        var benchmarkCase = await dbContext.BenchmarkCases
            .Include(x => x.BenchmarkSuite)
            .SingleOrDefaultAsync(x => x.Id == caseId && x.BenchmarkSuite.UserId == userId, cancellationToken)
            ?? throw new ApiException(StatusCodes.Status404NotFound, "Benchmark case not found", "The requested benchmark case could not be found.");

        dbContext.BenchmarkCases.Remove(benchmarkCase);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ReorderCasesAsync(Guid userId, Guid suiteId, ReorderCasesRequest request, CancellationToken cancellationToken)
    {
        var suite = await GetOwnedEntityAsync(userId, suiteId, cancellationToken);
        var casesById = suite.Cases.ToDictionary(x => x.Id);
        for (var index = 0; index < request.OrderedCaseIds.Count; index++)
        {
            if (casesById.TryGetValue(request.OrderedCaseIds[index], out var caseEntity))
            {
                caseEntity.SortOrder = index;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> ExportSuiteJsonAsync(Guid userId, Guid suiteId, CancellationToken cancellationToken)
    {
        var suite = await GetOwnedEntityAsync(userId, suiteId, cancellationToken);
        return JsonSerializer.Serialize(MapSuiteDetail(suite), JsonDefaults.Options);
    }

    public async Task<BenchmarkSuiteDto> ImportSuiteAsync(Guid userId, ImportSuiteRequest request, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Deserialize<BenchmarkSuiteDto>(request.JsonPayload, JsonDefaults.Options)
            ?? throw new ApiException(StatusCodes.Status400BadRequest, "Invalid import", "The supplied suite JSON payload is invalid.");

        var suite = new BenchmarkSuite
        {
            UserId = userId,
            Name = payload.Name,
            Description = payload.Description,
            Category = payload.Category,
            Visibility = payload.Visibility,
            TagsJson = JsonColumn.Serialize(payload.Tags),
            Cases = (payload.Cases ?? [])
                .OrderBy(x => x.SortOrder)
                .Select(caseDto => new BenchmarkCase
                {
                    Name = caseDto.Name,
                    Description = caseDto.Description,
                    Category = caseDto.Category,
                    SystemPrompt = caseDto.SystemPrompt,
                    UserPrompt = caseDto.UserPrompt,
                    ExpectedKeywordsJson = JsonColumn.Serialize(caseDto.ExpectedKeywords),
                    ForbiddenKeywordsJson = JsonColumn.Serialize(caseDto.ForbiddenKeywords),
                    ExpectedResponseFormat = caseDto.ExpectedResponseFormat,
                    ExpectedJsonFieldsJson = JsonColumn.Serialize(caseDto.ExpectedJsonFields),
                    JsonSchema = caseDto.JsonSchema,
                    MinimumLength = caseDto.MinimumLength,
                    MaximumLength = caseDto.MaximumLength,
                    MaxDurationMs = caseDto.MaxDurationMs,
                    Weight = caseDto.Weight,
                    EvaluationType = caseDto.EvaluationType,
                    ExpectedClassification = caseDto.ExpectedClassification,
                    ExpectedCodeElementsJson = JsonColumn.Serialize(caseDto.ExpectedCodeElements),
                    SortOrder = caseDto.SortOrder,
                    IsEnabled = caseDto.IsEnabled
                }).ToList()
        };

        dbContext.BenchmarkSuites.Add(suite);
        await SyncSuiteTagsAsync(userId, suite, payload.Tags, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        suite = await GetOwnedEntityAsync(userId, suite.Id, cancellationToken);
        return MapSuiteDetail(suite);
    }

    public Task<BenchmarkSuite> GetOwnedEntityAsync(Guid userId, Guid suiteId, CancellationToken cancellationToken)
    {
        return dbContext.BenchmarkSuites
            .Include(x => x.User)
            .ThenInclude(x => x.Settings)
            .Include(x => x.Cases.OrderBy(c => c.SortOrder))
            .Include(x => x.BenchmarkSuiteTags)
            .ThenInclude(x => x.Tag)
            .SingleOrDefaultAsync(x => x.Id == suiteId && x.UserId == userId, cancellationToken)
            .ContinueWith(task => task.Result ?? throw new ApiException(StatusCodes.Status404NotFound, "Benchmark suite not found", "The requested benchmark suite could not be found."), cancellationToken);
    }

    private async Task SyncSuiteTagsAsync(Guid userId, BenchmarkSuite suite, IEnumerable<string> tags, CancellationToken cancellationToken)
    {
        var normalizedTags = tags
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var existingTags = await dbContext.Tags.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        suite.BenchmarkSuiteTags.Clear();

        foreach (var tagValue in normalizedTags)
        {
            var slug = tagValue.Trim().ToLowerInvariant().Replace(' ', '-');
            var tag = existingTags.SingleOrDefault(x => x.Slug == slug);
            if (tag is null)
            {
                tag = new Tag { UserId = userId, Name = tagValue, Slug = slug };
                existingTags.Add(tag);
            }

            suite.BenchmarkSuiteTags.Add(new BenchmarkSuiteTag { BenchmarkSuite = suite, Tag = tag });
        }
    }

    private static BenchmarkCase CreateCaseEntity(UpsertBenchmarkCaseRequest request)
    {
        var benchmarkCase = new BenchmarkCase();
        ApplyCaseRequest(benchmarkCase, request);
        return benchmarkCase;
    }

    private static void ApplyCaseRequest(BenchmarkCase entity, UpsertBenchmarkCaseRequest request)
    {
        entity.Name = request.Name.Trim();
        entity.Description = request.Description.Trim();
        entity.Category = request.Category.Trim();
        entity.SystemPrompt = request.SystemPrompt;
        entity.UserPrompt = request.UserPrompt;
        entity.ExpectedKeywordsJson = JsonColumn.Serialize(request.ExpectedKeywords);
        entity.ForbiddenKeywordsJson = JsonColumn.Serialize(request.ForbiddenKeywords);
        entity.ExpectedResponseFormat = request.ExpectedResponseFormat;
        entity.ExpectedJsonFieldsJson = JsonColumn.Serialize(request.ExpectedJsonFields);
        entity.JsonSchema = request.JsonSchema;
        entity.MinimumLength = request.MinimumLength;
        entity.MaximumLength = request.MaximumLength;
        entity.MaxDurationMs = request.MaxDurationMs;
        entity.Weight = request.Weight;
        entity.EvaluationType = request.EvaluationType;
        entity.ExpectedClassification = request.ExpectedClassification;
        entity.ExpectedCodeElementsJson = JsonColumn.Serialize(request.ExpectedCodeElements);
        entity.SortOrder = request.SortOrder;
        entity.IsEnabled = request.IsEnabled;
    }

    private static BenchmarkSuiteDto MapSuiteSummary(BenchmarkSuite suite)
    {
        var creator = new AuthUserDto(
            suite.User.Id,
            suite.User.Email,
            suite.User.DisplayName,
            suite.User.Role,
            suite.User.IsDemo,
            suite.User.Settings is null
                ? new UserSettingsDto("dark", "Balanced", true, 0.4m, 768)
                : new UserSettingsDto(
                    suite.User.Settings.Theme,
                    suite.User.Settings.PreferredRankingProfile,
                    suite.User.Settings.EnableLocalProviders,
                    suite.User.Settings.DefaultTemperature,
                    suite.User.Settings.DefaultMaxTokens));

        return new BenchmarkSuiteDto(
            suite.Id,
            suite.Name,
            suite.Description,
            suite.Category,
            JsonColumn.DeserializeStringArray(suite.TagsJson),
            suite.Visibility,
            suite.Cases.Count,
            creator,
            suite.CreatedAt,
            suite.UpdatedAt);
    }

    private static BenchmarkSuiteDto MapSuiteDetail(BenchmarkSuite suite)
    {
        return MapSuiteSummary(suite) with
        {
            Cases = suite.Cases.OrderBy(x => x.SortOrder).Select(MapCase).ToArray()
        };
    }

    private static BenchmarkCaseDto MapCase(BenchmarkCase benchmarkCase)
    {
        return new BenchmarkCaseDto(
            benchmarkCase.Id,
            benchmarkCase.Name,
            benchmarkCase.Description,
            benchmarkCase.Category,
            benchmarkCase.SystemPrompt,
            benchmarkCase.UserPrompt,
            JsonColumn.DeserializeStringArray(benchmarkCase.ExpectedKeywordsJson),
            JsonColumn.DeserializeStringArray(benchmarkCase.ForbiddenKeywordsJson),
            benchmarkCase.ExpectedResponseFormat,
            JsonColumn.DeserializeStringArray(benchmarkCase.ExpectedJsonFieldsJson),
            benchmarkCase.JsonSchema,
            benchmarkCase.MinimumLength,
            benchmarkCase.MaximumLength,
            benchmarkCase.MaxDurationMs,
            benchmarkCase.Weight,
            benchmarkCase.EvaluationType,
            benchmarkCase.ExpectedClassification,
            JsonColumn.DeserializeStringArray(benchmarkCase.ExpectedCodeElementsJson),
            benchmarkCase.SortOrder,
            benchmarkCase.IsEnabled,
            benchmarkCase.CreatedAt,
            benchmarkCase.UpdatedAt);
    }

    private bool IsSqliteProvider()
    {
        return string.Equals(dbContext.Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal);
    }
}

public sealed class ProviderGateway(
    ILogger<ProviderGateway> logger) : IProviderGateway
{
    private static readonly IReadOnlyDictionary<string, MockProfile> MockProfiles = new Dictionary<string, MockProfile>(StringComparer.OrdinalIgnoreCase)
    {
        ["ModelForge Swift"] = new("ModelForge Swift", 450, 120, 0.68m, 0.88m, 0.04m, 0.02m),
        ["ModelForge Balanced"] = new("ModelForge Balanced", 820, 220, 0.84m, 0.97m, 0.01m, 0.01m),
        ["ModelForge Accurate"] = new("ModelForge Accurate", 1650, 520, 0.94m, 0.93m, 0.005m, 0.005m),
        ["ModelForge Experimental"] = new("ModelForge Experimental", 1100, 360, 0.73m, 0.61m, 0.15m, 0.18m)
    };

    public async Task<ModelConnectionResultDto> TestConnectionAsync(ModelEndpoint endpoint, string? decryptedApiKey, CancellationToken cancellationToken)
    {
        var startedAt = DateTimeOffset.UtcNow;

        try
        {
            var availableModels = await GetAvailableModelsAsync(endpoint, decryptedApiKey, cancellationToken);
            var durationMs = (decimal)(DateTimeOffset.UtcNow - startedAt).TotalMilliseconds;
            return new ModelConnectionResultDto(true, "Connection successful.", ConnectionHealth.Healthy, durationMs, availableModels);
        }
        catch (ApiException exception)
        {
            var durationMs = (decimal)(DateTimeOffset.UtcNow - startedAt).TotalMilliseconds;
            return new ModelConnectionResultDto(false, exception.Message, ConnectionHealth.Failed, durationMs);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Model connection test failed for {Provider} {BaseUrl}", endpoint.Provider, endpoint.BaseUrl);
            var durationMs = (decimal)(DateTimeOffset.UtcNow - startedAt).TotalMilliseconds;
            return new ModelConnectionResultDto(false, "Connection test failed.", ConnectionHealth.Failed, durationMs);
        }
    }

    public async Task<IReadOnlyCollection<string>> GetAvailableModelsAsync(ModelEndpoint endpoint, string? decryptedApiKey, CancellationToken cancellationToken)
    {
        if (endpoint.Provider == ModelProvider.Mock)
        {
            return MockProfiles.Keys.ToArray();
        }

        var client = BuildClient(endpoint, decryptedApiKey);
        return endpoint.Provider switch
        {
            ModelProvider.Ollama => await GetOllamaModelsAsync(client, endpoint, cancellationToken),
            ModelProvider.LmStudio or ModelProvider.OpenAiCompatible => await GetOpenAiModelsAsync(client, endpoint, cancellationToken),
            ModelProvider.CustomHttp => [endpoint.ModelName],
            _ => throw new ApiException(StatusCodes.Status400BadRequest, "Unsupported provider", "The requested provider is not supported.")
        };
    }

    public async Task<CompletionExecutionResult> CompleteAsync(ModelEndpoint endpoint, string? decryptedApiKey, CompletionRequestEnvelope request, CancellationToken cancellationToken)
    {
        if (endpoint.Provider == ModelProvider.Mock)
        {
            return await CompleteMockAsync(endpoint, request, cancellationToken);
        }

        var client = BuildClient(endpoint, decryptedApiKey);
        return endpoint.Provider switch
        {
            ModelProvider.Ollama => await CompleteOllamaAsync(client, endpoint, request, cancellationToken),
            ModelProvider.LmStudio or ModelProvider.OpenAiCompatible => await CompleteOpenAiCompatibleAsync(client, endpoint, request, cancellationToken),
            ModelProvider.CustomHttp => await CompleteCustomAsync(client, endpoint, request, cancellationToken),
            _ => throw new ApiException(StatusCodes.Status400BadRequest, "Unsupported provider", "The requested provider is not supported.")
        };
    }

    private static HttpClient BuildClient(ModelEndpoint endpoint, string? decryptedApiKey)
    {
        var client = new HttpClient
        {
            BaseAddress = new Uri(endpoint.BaseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(endpoint.RequestTimeoutSeconds)
        };

        if (!string.IsNullOrWhiteSpace(decryptedApiKey))
        {
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", decryptedApiKey);
        }

        return client;
    }

    private static async Task<IReadOnlyCollection<string>> GetOllamaModelsAsync(HttpClient client, ModelEndpoint endpoint, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync("api/tags", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new ApiException(StatusCodes.Status502BadGateway, "Provider request failed", "Ollama did not return a successful model list response.");
        }

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var models = json.RootElement.TryGetProperty("models", out var list)
            ? list.EnumerateArray().Select(item => item.GetProperty("name").GetString() ?? endpoint.ModelName).ToArray()
            : [endpoint.ModelName];

        return models;
    }

    private static async Task<IReadOnlyCollection<string>> GetOpenAiModelsAsync(HttpClient client, ModelEndpoint endpoint, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync("v1/models", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new ApiException(StatusCodes.Status502BadGateway, "Provider request failed", "The OpenAI-compatible endpoint did not return a successful model list response.");
        }

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var models = json.RootElement.TryGetProperty("data", out var data)
            ? data.EnumerateArray().Select(item => item.GetProperty("id").GetString() ?? endpoint.ModelName).ToArray()
            : [endpoint.ModelName];

        return models;
    }

    private static async Task<CompletionExecutionResult> CompleteOpenAiCompatibleAsync(HttpClient client, ModelEndpoint endpoint, CompletionRequestEnvelope request, CancellationToken cancellationToken)
    {
        var payload = new
        {
            model = endpoint.ModelName,
            stream = false,
            temperature = request.Temperature,
            top_p = 1,
            max_tokens = request.MaxTokens,
            messages = new[]
            {
                new { role = "system", content = request.SystemPrompt },
                new { role = "user", content = request.Prompt }
            }
        };

        var started = DateTimeOffset.UtcNow;
        using var response = await client.PostAsJsonAsync("v1/chat/completions", payload, JsonDefaults.Options, cancellationToken);
        var durationMs = (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds;
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new CompletionExecutionResult(false, string.Empty, "text", durationMs, durationMs / 4, 0, true, "Provider returned an error response.");
        }

        using var json = JsonDocument.Parse(content);
        var text = json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
        var outputTokens = json.RootElement.TryGetProperty("usage", out var usage) && usage.TryGetProperty("completion_tokens", out var completionTokens)
            ? completionTokens.GetInt32()
            : EstimateTokens(text);

        return new CompletionExecutionResult(true, text, "text", durationMs, Math.Max(40, durationMs / 4), outputTokens, !json.RootElement.TryGetProperty("usage", out _), null);
    }

    private static async Task<CompletionExecutionResult> CompleteOllamaAsync(HttpClient client, ModelEndpoint endpoint, CompletionRequestEnvelope request, CancellationToken cancellationToken)
    {
        var payload = new
        {
            model = endpoint.ModelName,
            prompt = request.Prompt,
            system = request.SystemPrompt,
            stream = false,
            options = new
            {
                temperature = request.Temperature,
                num_predict = request.MaxTokens
            }
        };

        var started = DateTimeOffset.UtcNow;
        using var response = await client.PostAsJsonAsync("api/generate", payload, JsonDefaults.Options, cancellationToken);
        var durationMs = (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds;
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new CompletionExecutionResult(false, string.Empty, "text", durationMs, durationMs / 3, 0, true, "Provider returned an error response.");
        }

        using var json = JsonDocument.Parse(content);
        var text = json.RootElement.TryGetProperty("response", out var responseElement)
            ? responseElement.GetString() ?? string.Empty
            : string.Empty;
        return new CompletionExecutionResult(true, text, "text", durationMs, Math.Max(60, durationMs / 3), EstimateTokens(text), true, null);
    }

    private static async Task<CompletionExecutionResult> CompleteCustomAsync(HttpClient client, ModelEndpoint endpoint, CompletionRequestEnvelope request, CancellationToken cancellationToken)
    {
        var payload = new
        {
            model = endpoint.ModelName,
            systemPrompt = request.SystemPrompt,
            prompt = request.Prompt,
            temperature = request.Temperature,
            maxTokens = request.MaxTokens,
            stream = request.Stream
        };

        var started = DateTimeOffset.UtcNow;
        using var response = await client.PostAsJsonAsync(string.Empty, payload, JsonDefaults.Options, cancellationToken);
        var durationMs = (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds;
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new CompletionExecutionResult(false, string.Empty, "text", durationMs, durationMs / 3, 0, true, "Provider returned an error response.");
        }

        string responseText;
        try
        {
            using var json = JsonDocument.Parse(content);
            responseText = json.RootElement.TryGetProperty("text", out var textElement)
                ? textElement.GetString() ?? string.Empty
                : content;
        }
        catch (JsonException)
        {
            responseText = content;
        }

        return new CompletionExecutionResult(true, responseText, "text", durationMs, Math.Max(50, durationMs / 3), EstimateTokens(responseText), true, null);
    }

    private static Task<CompletionExecutionResult> CompleteMockAsync(ModelEndpoint endpoint, CompletionRequestEnvelope request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var profile = MockProfiles.TryGetValue(endpoint.ModelName, out var configured)
            ? configured
            : MockProfiles["ModelForge Balanced"];

        var seed = DeterministicSeed(endpoint.ModelName, request.SystemPrompt, request.Prompt, request.Temperature.ToString("F2"));
        var random = new Random(seed);
        var failureRoll = random.NextDouble();
        if (failureRoll < (double)profile.FailureRate)
        {
            return Task.FromResult(new CompletionExecutionResult(
                false,
                string.Empty,
                "text",
                profile.BaseLatencyMs + random.Next(120, 420),
                profile.BaseTtftMs,
                0,
                true,
                "Deterministic mock failure occurred."));
        }

        var response = GenerateMockResponse(profile, request.Prompt, request.SystemPrompt, random);
        var isJson = response.TrimStart().StartsWith("{", StringComparison.Ordinal);
        var duration = profile.BaseLatencyMs + random.Next(0, 240) + (int)((1m - profile.QualityFactor) * 900);
        var ttft = profile.BaseTtftMs + random.Next(0, 90);
        return Task.FromResult(new CompletionExecutionResult(
            true,
            response,
            isJson ? "json" : "text",
            duration,
            ttft,
            EstimateTokens(response),
            true,
            null));
    }

    private static string GenerateMockResponse(MockProfile profile, string prompt, string systemPrompt, Random random)
    {
        if (prompt.Contains("json", StringComparison.OrdinalIgnoreCase) || systemPrompt.Contains("json", StringComparison.OrdinalIgnoreCase))
        {
            var validJson = random.NextDouble() >= (double)profile.JsonInvalidRate;
            if (!validJson)
            {
                return "{\"summary\":\"invalid-json\",\"score\":";
            }

            return JsonSerializer.Serialize(new
            {
                summary = $"Mock summary for {profile.Name}",
                verdict = profile.QualityFactor > 0.85m ? "high" : "medium",
                confidence = Math.Round(0.71 + (double)profile.QualityFactor / 4, 2),
                highlights = new[]
                {
                    "deterministic",
                    "reproducible",
                    "benchmark-ready"
                }
            }, JsonDefaults.Options);
        }

        if (prompt.Contains("classify", StringComparison.OrdinalIgnoreCase) || prompt.Contains("sentiment", StringComparison.OrdinalIgnoreCase))
        {
            return profile.QualityFactor > 0.8m
                ? "Label: positive\nReason: The text uses confident and constructive language."
                : "Label: neutral\nReason: The wording is brief and partly ambiguous.";
        }

        if (prompt.Contains("code", StringComparison.OrdinalIgnoreCase))
        {
            return """
                ```ts
                export function createModelForgeSummary(input: string) {
                  return `ModelForge processed: ${input.trim()}`;
                }
                ```
                """;
        }

        var adjective = profile.Name switch
        {
            "ModelForge Swift" => "concise",
            "ModelForge Accurate" => "thorough",
            "ModelForge Experimental" => "unconventional",
            _ => "balanced"
        };

        var trailingNote = profile.Name == "ModelForge Swift" && random.NextDouble() < 0.35
            ? " Short answer by design."
            : " This response is deterministic and suitable for portfolio demos.";

        return $"This {adjective} mock response addresses the prompt: {prompt.Trim()}.{trailingNote}";
    }

    private static int DeterministicSeed(params string[] values)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', values)));
        return BitConverter.ToInt32(bytes, 0);
    }

    private static int EstimateTokens(string text)
    {
        return Math.Max(16, (int)Math.Ceiling(text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length * 1.35));
    }

    private sealed record MockProfile(
        string Name,
        int BaseLatencyMs,
        int BaseTtftMs,
        decimal QualityFactor,
        decimal StabilityFactor,
        decimal FailureRate,
        decimal JsonInvalidRate);
}
