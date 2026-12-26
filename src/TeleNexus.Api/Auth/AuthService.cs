using Microsoft.AspNetCore.Identity;
using TeleNexus.Application.Auth;
using TeleNexus.Infrastructure.Identity;

namespace TeleNexus.Api.Auth;

public sealed class AuthService
{
    private readonly UserManager<ApplicationUser> _userManager;

    private readonly SignInManager<ApplicationUser> _signInManager;

    private readonly JwtTokenService _jwtTokenService;

    private readonly RefreshTokenService _refreshTokenService;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        JwtTokenService jwtTokenService,
        RefreshTokenService refreshTokenService)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _jwtTokenService = jwtTokenService;
        _refreshTokenService = refreshTokenService;
    }

    public async Task<LoginResponse?> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(
            request.Email.Trim());

        if (user is null || !user.IsActive)
        {
            return null;
        }

        // Two-factor authentication will be implemented later.
        if (await _userManager.GetTwoFactorEnabledAsync(user))
        {
            return null;
        }

        var signInResult =
            await _signInManager.CheckPasswordSignInAsync(
                user,
                request.Password,
                lockoutOnFailure: true);

        if (!signInResult.Succeeded)
        {
            return null;
        }

        // Update the last successful login timestamp.
        user.LastLoginAtUtc = DateTime.UtcNow;

        var updateResult =
            await _userManager.UpdateAsync(user);

        if (!updateResult.Succeeded)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);

        // Create an authentication session and refresh token.
        var sessionGrant =
            await _refreshTokenService.CreateAsync(
                user,
                cancellationToken);

        // Generate an access token linked to the session.
        var accessToken = _jwtTokenService.Create(
            user,
            roles,
            sessionGrant.SessionId,
            sessionGrant.ExpiresAtUtc);

        var userDto = CreateUserDto(user, roles);

        return new LoginResponse(
            accessToken.Token,
            "Bearer",
            accessToken.ExpiresAtUtc,
            userDto,
            sessionGrant.RefreshToken,
            sessionGrant.ExpiresAtUtc,
            sessionGrant.SessionId);
    }

    public async Task<LoginResponse?> RefreshAsync(
    RefreshRequest request,
    CancellationToken cancellationToken = default)
{
    // Validate and rotate the submitted refresh token.
    var sessionGrant =
        await _refreshTokenService.RotateAsync(
            request.RefreshToken,
            cancellationToken);

    if (sessionGrant is null)
    {
        return null;
    }

    var user = await _userManager.FindByIdAsync(
        sessionGrant.UserId.ToString());

    if (user is null ||
        !user.IsActive ||
        sessionGrant.ExpiresAtUtc <= DateTime.UtcNow)
    {
        return null;
    }

    if (await _userManager.GetTwoFactorEnabledAsync(user))
    {
        return null;
    }

    // Retrieve the user's current roles.
    var roles = await _userManager.GetRolesAsync(user);

    // Generate a new access token.
    var accessToken = _jwtTokenService.Create(
        user,
        roles,
        sessionGrant.SessionId,
        sessionGrant.ExpiresAtUtc);

    var userDto = CreateUserDto(user, roles);

    return new LoginResponse(
        accessToken.Token,
        "Bearer",
        accessToken.ExpiresAtUtc,
        userDto,
        sessionGrant.RefreshToken,
        sessionGrant.ExpiresAtUtc,
        sessionGrant.SessionId);
}

public async Task<bool> LogoutAsync(
    Guid userId,
    Guid sessionId,
    CancellationToken cancellationToken = default)
{
    return await _refreshTokenService.RevokeAsync(
        userId,
        sessionId,
        cancellationToken);
}

    public async Task<AuthUserDto?> GetCurrentUserAsync(
        Guid userId)
    {
        var user = await _userManager.FindByIdAsync(
            userId.ToString());

        if (user is null || !user.IsActive)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);

        return CreateUserDto(user, roles);
    }

    private static AuthUserDto CreateUserDto(
        ApplicationUser user,
        IEnumerable<string> roles)
    {
        return new AuthUserDto(
            user.Id,
            user.Email ?? string.Empty,
            user.DisplayName,
            roles.ToArray(),
            user.LastLoginAtUtc);
    }
}