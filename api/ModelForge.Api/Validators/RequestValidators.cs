using FluentValidation;
using ModelForge.Api.Contracts;
using ModelForge.Api.Domain;

namespace ModelForge.Api.Validators;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.DisplayName).NotEmpty().MinimumLength(2).MaximumLength(200);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(12).MaximumLength(128);
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
    }
}

public sealed class UpdateUserSettingsRequestValidator : AbstractValidator<UpdateUserSettingsRequest>
{
    public UpdateUserSettingsRequestValidator()
    {
        RuleFor(x => x.Theme).Must(value => value is "dark" or "light");
        RuleFor(x => x.PreferredRankingProfile)
            .Must(value => Enum.TryParse<RankingProfile>(value, true, out _));
        RuleFor(x => x.DefaultTemperature).InclusiveBetween(0m, 2m);
        RuleFor(x => x.DefaultMaxTokens).InclusiveBetween(16, 8192);
    }
}

public sealed class UpsertModelRequestValidator : AbstractValidator<UpsertModelRequest>
{
    public UpsertModelRequestValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(800);
        RuleFor(x => x.ModelName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.BaseUrl).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.ContextWindow).InclusiveBetween(256, 1048576);
        RuleFor(x => x.MaxOutputTokens).InclusiveBetween(16, 16384);
        RuleFor(x => x.RequestTimeoutSeconds).InclusiveBetween(5, 300);
        RuleForEach(x => x.Tags).MaximumLength(40);
    }
}

public sealed class UpsertSuiteRequestValidator : AbstractValidator<UpsertSuiteRequest>
{
    public UpsertSuiteRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(1200);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(80);
        RuleForEach(x => x.Tags).MaximumLength(40);
    }
}

public sealed class UpsertBenchmarkCaseRequestValidator : AbstractValidator<UpsertBenchmarkCaseRequest>
{
    public UpsertBenchmarkCaseRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(1200);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(80);
        RuleFor(x => x.SystemPrompt).MaximumLength(12000);
        RuleFor(x => x.UserPrompt).NotEmpty().MaximumLength(20000);
        RuleFor(x => x.ExpectedResponseFormat).NotEmpty().MaximumLength(80);
        RuleFor(x => x.JsonSchema).MaximumLength(12000);
        RuleFor(x => x.MaxDurationMs).InclusiveBetween(500, 180000);
        RuleFor(x => x.Weight).InclusiveBetween(0.1m, 10m);
        RuleFor(x => x.MinimumLength)
            .GreaterThanOrEqualTo(0)
            .When(x => x.MinimumLength.HasValue);
        RuleFor(x => x.MaximumLength)
            .GreaterThanOrEqualTo(1)
            .When(x => x.MaximumLength.HasValue);
        RuleFor(x => x.MaximumLength)
            .GreaterThanOrEqualTo(x => x.MinimumLength ?? 0)
            .When(x => x.MinimumLength.HasValue && x.MaximumLength.HasValue);
        RuleForEach(x => x.ExpectedKeywords).MaximumLength(120);
        RuleForEach(x => x.ForbiddenKeywords).MaximumLength(120);
        RuleForEach(x => x.ExpectedJsonFields).MaximumLength(120);
        RuleForEach(x => x.ExpectedCodeElements).MaximumLength(120);
    }
}

public sealed class ReorderCasesRequestValidator : AbstractValidator<ReorderCasesRequest>
{
    public ReorderCasesRequestValidator()
    {
        RuleFor(x => x.OrderedCaseIds).NotEmpty();
    }
}

public sealed class ImportSuiteRequestValidator : AbstractValidator<ImportSuiteRequest>
{
    public ImportSuiteRequestValidator()
    {
        RuleFor(x => x.JsonPayload).NotEmpty().MaximumLength(200000);
    }
}

public sealed class CreateRunRequestValidator : AbstractValidator<CreateRunRequest>
{
    public CreateRunRequestValidator()
    {
        RuleFor(x => x.SuiteId).NotEmpty();
        RuleFor(x => x.ModelIds).NotEmpty();
        RuleForEach(x => x.ModelIds).NotEmpty();
        RuleFor(x => x.Temperature).InclusiveBetween(0m, 2m);
        RuleFor(x => x.TopP).InclusiveBetween(0.1m, 1m);
        RuleFor(x => x.MaxTokens).InclusiveBetween(16, 8192);
        RuleFor(x => x.Repetitions).InclusiveBetween(1, 5);
        RuleFor(x => x.RequestTimeoutSeconds).InclusiveBetween(5, 300);
        RuleFor(x => x.Parallelism).InclusiveBetween(1, 8);
        RuleFor(x => x.OverrideSystemPrompt).MaximumLength(12000);
        RuleForEach(x => x.StopSequences).MaximumLength(120);
    }
}

public sealed class PlaygroundCompletionRequestValidator : AbstractValidator<PlaygroundCompletionRequest>
{
    public PlaygroundCompletionRequestValidator()
    {
        RuleFor(x => x.ModelId).NotEmpty();
        RuleFor(x => x.SystemPrompt).MaximumLength(12000);
        RuleFor(x => x.Prompt).NotEmpty().MaximumLength(20000);
        RuleFor(x => x.Temperature).InclusiveBetween(0m, 2m);
        RuleFor(x => x.MaxTokens).InclusiveBetween(16, 4096);
    }
}

public sealed class PlaygroundCompareRequestValidator : AbstractValidator<PlaygroundCompareRequest>
{
    public PlaygroundCompareRequestValidator()
    {
        RuleFor(x => x.ModelIds).NotEmpty().Must(ids => ids.Distinct().Count() == ids.Count);
        RuleForEach(x => x.ModelIds).NotEmpty();
        RuleFor(x => x.SystemPrompt).MaximumLength(12000);
        RuleFor(x => x.Prompt).NotEmpty().MaximumLength(20000);
        RuleFor(x => x.Temperature).InclusiveBetween(0m, 2m);
        RuleFor(x => x.MaxTokens).InclusiveBetween(16, 4096);
    }
}
