using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeleNexus.Api.Auth;
using TeleNexus.Application.Auth;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Authorize]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    private readonly IWebHostEnvironment _environment;

    public AuthController(
        AuthService authService,
        IWebHostEnvironment environment)
    {
        _authService = authService;
        _environment = environment;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var result = await _authService.LoginAsync(
            request,
            cancellationToken);

        if (result is null)
        {
            return Unauthorized(new
            {
                message =
                    "Invalid credentials or account unavailable."
            });
        }

        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<LoginResponse>> Refresh(
        [FromBody] RefreshRequest request,
        CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var result = await _authService.RefreshAsync(
            request,
            cancellationToken);

        if (result is null)
        {
            return Unauthorized(new
            {
                message =
                    "Invalid or expired authentication session."
            });
        }

        return Ok(result);
    }

    [HttpPost("logout")]
public async Task<IActionResult> Logout(
    CancellationToken cancellationToken)
{
    if (!_environment.IsDevelopment())
    {
        return NotFound();
    }

    var subject = User.FindFirst(
        JwtRegisteredClaimNames.Sub)?.Value;

    var sessionClaim = User.FindFirst("sid")?.Value;

    if (!Guid.TryParse(subject, out var userId) ||
        !Guid.TryParse(sessionClaim, out var sessionId))
    {
        return Unauthorized();
    }

    var revoked = await _authService.LogoutAsync(
        userId,
        sessionId,
        cancellationToken);

    if (!revoked)
    {
        return Unauthorized();
    }

    return NoContent();
}

    [HttpGet("me")]
    public async Task<ActionResult<AuthUserDto>> Me()
    {
        var subject = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var userId))
        {
            return Unauthorized();
        }

        var user = await _authService.GetCurrentUserAsync(
            userId);

        if (user is null)
        {
            return Unauthorized();
        }

        return Ok(user);
    }
}