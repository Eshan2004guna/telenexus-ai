using System.ComponentModel.DataAnnotations;

namespace TeleNexus.Application.Auth;

public sealed class LoginRequest
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(1024)]
    public string Password { get; set; } = string.Empty;
}

public sealed record AuthUserDto(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    DateTime? LastLoginAtUtc
);

public sealed class LoginResponse(
    string accessToken,
    string tokenType,
    DateTime expiresAtUtc,
    AuthUserDto user,
    string refreshToken,
    DateTime refreshTokenExpiresAtUtc,
    Guid sessionId)
{
    public string AccessToken { get; } = accessToken;

    public string TokenType { get; } = tokenType;

    public DateTime ExpiresAtUtc { get; } = expiresAtUtc;

    public AuthUserDto User { get; } = user;

    public string RefreshToken { get; } = refreshToken;

    public DateTime RefreshTokenExpiresAtUtc { get; } =
        refreshTokenExpiresAtUtc;

    public Guid SessionId { get; } = sessionId;
}

public sealed class RefreshRequest
{
    [Required]
    [StringLength(64, MinimumLength = 64)]
    public string RefreshToken { get; set; } = string.Empty;
}