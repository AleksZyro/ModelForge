using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelForge.Api.Contracts;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Controllers;

[ApiController]
[Route("api/settings")]
[Authorize]
public sealed class SettingsController(IAuthService authService) : ControllerBase
{
    [HttpGet]
    public async Task<UserSettingsDto> Get(CancellationToken cancellationToken)
    {
        var user = await authService.GetCurrentUserAsync(User.GetRequiredUserId(), cancellationToken);
        return user.Settings;
    }

    [HttpPut]
    public Task<UserSettingsDto> Update(UpdateUserSettingsRequest request, CancellationToken cancellationToken)
    {
        return authService.UpdateSettingsAsync(User.GetRequiredUserId(), request, cancellationToken);
    }
}
