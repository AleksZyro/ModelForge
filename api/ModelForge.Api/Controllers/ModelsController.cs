using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelForge.Api.Contracts;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Controllers;

[ApiController]
[Route("api/models")]
[Authorize]
public sealed class ModelsController(IModelCatalogService modelCatalogService) : ControllerBase
{
    [HttpGet]
    public Task<PagedResponse<ModelEndpointDto>> GetModels([FromQuery] QueryParameters query, CancellationToken cancellationToken)
    {
        return modelCatalogService.GetModelsAsync(User.GetRequiredUserId(), query, cancellationToken);
    }

    [HttpGet("{id:guid}")]
    public Task<ModelEndpointDto> GetModel(Guid id, CancellationToken cancellationToken)
    {
        return modelCatalogService.GetModelAsync(User.GetRequiredUserId(), id, cancellationToken);
    }

    [HttpPost]
    public Task<ModelEndpointDto> CreateModel(UpsertModelRequest request, CancellationToken cancellationToken)
    {
        return modelCatalogService.CreateModelAsync(User.GetRequiredUserId(), request, cancellationToken);
    }

    [HttpPut("{id:guid}")]
    public Task<ModelEndpointDto> UpdateModel(Guid id, UpsertModelRequest request, CancellationToken cancellationToken)
    {
        return modelCatalogService.UpdateModelAsync(User.GetRequiredUserId(), id, request, cancellationToken);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteModel(Guid id, CancellationToken cancellationToken)
    {
        await modelCatalogService.DeleteModelAsync(User.GetRequiredUserId(), id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/test")]
    public Task<ModelConnectionResultDto> Test(Guid id, CancellationToken cancellationToken)
    {
        return modelCatalogService.TestConnectionAsync(User.GetRequiredUserId(), id, cancellationToken);
    }

    [HttpPost("{id:guid}/duplicate")]
    public Task<ModelEndpointDto> Duplicate(Guid id, CancellationToken cancellationToken)
    {
        return modelCatalogService.DuplicateModelAsync(User.GetRequiredUserId(), id, cancellationToken);
    }

    [HttpGet("{id:guid}/available-models")]
    public Task<IReadOnlyCollection<string>> AvailableModels(Guid id, CancellationToken cancellationToken)
    {
        return modelCatalogService.GetAvailableModelsAsync(User.GetRequiredUserId(), id, cancellationToken);
    }
}
