using Microsoft.IdentityModel.Tokens;

namespace TeleNexus.Api.Auth;

public sealed record JwtSettings(
    string Issuer,
    string Audience,
    SymmetricSecurityKey SigningKey,
    TimeSpan AccessTokenLifetime)
{
    public static JwtSettings Load(
        IConfiguration configuration)
    {
        var issuer =
            configuration["Jwt:Issuer"];

        var audience =
            configuration["Jwt:Audience"];

        var encodedKey =
            configuration["Jwt:SigningKey"];

        if (string.IsNullOrWhiteSpace(issuer))
        {
            throw new InvalidOperationException(
                "JWT issuer is missing.");
        }

        if (string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException(
                "JWT audience is missing.");
        }

        if (string.IsNullOrWhiteSpace(encodedKey))
        {
            throw new InvalidOperationException(
                "JWT signing key is missing.");
        }

        byte[] keyBytes;

        try
        {
            keyBytes =
                Convert.FromBase64String(encodedKey);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(
                "JWT signing key must be valid Base64.");
        }

        if (keyBytes.Length < 32)
        {
            throw new InvalidOperationException(
                "JWT signing key must be at least 32 bytes.");
        }

        return new JwtSettings(
            issuer,
            audience,
            new SymmetricSecurityKey(keyBytes),
            TimeSpan.FromMinutes(15));
    }
}