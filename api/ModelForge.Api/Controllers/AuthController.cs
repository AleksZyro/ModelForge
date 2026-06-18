using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelForge.Api.Contracts;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public Task<AuthSessionDto> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        return authService.RegisterAsync(request, HttpContext, cancellationToken);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public Task<AuthSessionDto> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        return authService.LoginAsync(request, HttpContext, cancellationToken);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public Task<AuthSessionDto> Refresh(CancellationToken cancellationToken)
    {
        return authService.RefreshAsync(HttpContext, cancellationToken);
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(HttpContext, cancellationToken);
        return Ok(new ApiMessageResponse("Logged out."));
    }

    [HttpGet("me")]
    [Authorize]
    public Task<AuthUserDto> Me(CancellationToken cancellationToken)
    {
        return authService.GetCurrentUserAsync(User.GetRequiredUserId(), cancellationToken);
    }
}
