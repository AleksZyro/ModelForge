using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize]
public sealed class DashboardController(IDashboardService dashboardService) : ControllerBase
{
    [HttpGet]
    public Task<ModelForge.Api.Contracts.DashboardDto> Get(CancellationToken cancellationToken)
    {
        return dashboardService.GetDashboardAsync(User.GetRequiredUserId(), cancellationToken);
    }

    [HttpGet("activity")]
    public async Task<object> GetActivity(CancellationToken cancellationToken)
    {
        var dashboard = await dashboardService.GetDashboardAsync(User.GetRequiredUserId(), cancellationToken);
        return new { dashboard.RecentRuns, dashboard.RunningRuns };
    }

    [HttpGet("statistics")]
    public async Task<object> GetStatistics(CancellationToken cancellationToken)
    {
        var dashboard = await dashboardService.GetDashboardAsync(User.GetRequiredUserId(), cancellationToken);
        return new
        {
            dashboard.Kpis,
            dashboard.ResponseTimeSeries,
            dashboard.QualityByModel,
            dashboard.TokensPerSecond,
            dashboard.ErrorRate,
            dashboard.ModelRanking,
            dashboard.RunsPerDay
        };
    }
}
