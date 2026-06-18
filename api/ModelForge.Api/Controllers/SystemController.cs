using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Controllers;

[ApiController]
[Route("api/system")]
[Authorize]
public sealed class SystemController(ISystemStatusService systemStatusService) : ControllerBase
{
    [HttpGet("status")]
    public Task<ModelForge.Api.Contracts.SystemStatusDto> GetStatus(CancellationToken cancellationToken)
    {
        return systemStatusService.GetStatusAsync(cancellationToken);
    }
}
