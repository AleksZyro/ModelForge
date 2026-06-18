using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelForge.Api.Contracts;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Controllers;

[ApiController]
[Route("api/runs")]
[Authorize]
public sealed class RunsController(IRunService runService) : ControllerBase
{
    [HttpGet]
    public Task<PagedResponse<RunSummaryDto>> GetRuns([FromQuery] QueryParameters query, CancellationToken cancellationToken)
    {
        return runService.GetRunsAsync(User.GetRequiredUserId(), query, cancellationToken);
    }

    [HttpGet("{id:guid}")]
    public Task<RunDetailDto> GetRun(Guid id, CancellationToken cancellationToken)
    {
        return runService.GetRunAsync(User.GetRequiredUserId(), id, cancellationToken);
    }

    [HttpPost]
    public Task<RunSummaryDto> CreateRun(CreateRunRequest request, CancellationToken cancellationToken)
    {
        return runService.CreateRunAsync(User.GetRequiredUserId(), request, cancellationToken);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        await runService.CancelRunAsync(User.GetRequiredUserId(), id, cancellationToken);
        return Ok(new ApiMessageResponse("Cancellation requested."));
    }

    [HttpPost("{id:guid}/retry")]
    public Task<RunSummaryDto> Retry(Guid id, CancellationToken cancellationToken)
    {
        return runService.RetryRunAsync(User.GetRequiredUserId(), id, cancellationToken);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await runService.DeleteRunAsync(User.GetRequiredUserId(), id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/comparison")]
    public Task<RunComparisonDto> Comparison(Guid id, [FromQuery] string? profile, [FromQuery] decimal? qualityWeight, [FromQuery] decimal? speedWeight, [FromQuery] decimal? stabilityWeight, CancellationToken cancellationToken)
    {
        return runService.GetComparisonAsync(User.GetRequiredUserId(), id, profile, qualityWeight, speedWeight, stabilityWeight, cancellationToken);
    }
}
