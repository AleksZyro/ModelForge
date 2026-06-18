using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelForge.Api.Contracts;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Controllers;

[ApiController]
[Route("api/playground")]
[Authorize]
public sealed class PlaygroundController(
    IModelCatalogService modelCatalogService,
    IProviderGateway providerGateway,
    IEncryptionService encryptionService) : ControllerBase
{
    [HttpPost("completions")]
    public async Task<PlaygroundResponseDto> Complete(PlaygroundCompletionRequest request, CancellationToken cancellationToken)
    {
        var model = await modelCatalogService.GetOwnedEntityAsync(User.GetRequiredUserId(), request.ModelId, cancellationToken);
        var apiKey = model.Secret is null ? null : encryptionService.Decrypt(model.Secret.EncryptedApiKey);
        var result = await providerGateway.CompleteAsync(
            model,
            apiKey,
            new CompletionRequestEnvelope(request.SystemPrompt, request.Prompt, request.Temperature, request.MaxTokens, request.Stream),
            cancellationToken);

        return new PlaygroundResponseDto(
            model.Id,
            model.DisplayName,
            model.Provider.ToString(),
            model.ModelName,
            result.ResponseText,
            result.DurationMs,
            result.TimeToFirstTokenMs,
            result.OutputTokens,
            result.TokensEstimated,
            result.Success,
            result.ErrorMessage);
    }

    [HttpPost("compare")]
    public async Task<IReadOnlyCollection<PlaygroundResponseDto>> Compare(PlaygroundCompareRequest request, CancellationToken cancellationToken)
    {
        var responses = new List<PlaygroundResponseDto>();
        foreach (var modelId in request.ModelIds.Distinct())
        {
            responses.Add(await Complete(new PlaygroundCompletionRequest
            {
                ModelId = modelId,
                SystemPrompt = request.SystemPrompt,
                Prompt = request.Prompt,
                Temperature = request.Temperature,
                MaxTokens = request.MaxTokens,
                Stream = request.Stream
            }, cancellationToken));
        }

        return responses;
    }
}
