using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using TeleNexus.Infrastructure.Identity;

namespace TeleNexus.Api.Auth;

public sealed record AccessToken(
    string Token,
    DateTime ExpiresAtUtc);

public sealed class JwtTokenService
{
    private readonly JwtSettings _settings;

    public JwtTokenService(JwtSettings settings)
    {
        _settings = settings;
    }

    public AccessToken Create(
        ApplicationUser user,
        IEnumerable<string> roles,
        Guid sessionId,
        DateTime sessionExpiresAtUtc)
    {
        var now = DateTime.UtcNow;

        var accessTokenExpiry =
            now.Add(_settings.AccessTokenLifetime);

        var expiresAt = accessTokenExpiry < sessionExpiresAtUtc
            ? accessTokenExpiry
            : sessionExpiresAtUtc;

        if (expiresAt <= now)
        {
            throw new InvalidOperationException(
                "Authentication session has expired.");
        }

        var issuedAt = new DateTimeOffset(now)
            .ToUnixTimeSeconds()
            .ToString(CultureInfo.InvariantCulture);

        var claims = new List<Claim>
        {
            new(
                JwtRegisteredClaimNames.Sub,
                user.Id.ToString()),

            new(
                JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString()),

            new(
                JwtRegisteredClaimNames.Iat,
                issuedAt,
                ClaimValueTypes.Integer64),

            new("name", user.DisplayName),

            new("sid", sessionId.ToString())
        };

        foreach (var role in roles.Distinct())
        {
            claims.Add(new Claim("role", role));
        }

        var credentials = new SigningCredentials(
            _settings.SigningKey,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials);

        var tokenHandler = new JwtSecurityTokenHandler();

        return new AccessToken(
            tokenHandler.WriteToken(token),
            expiresAt);
    }
}