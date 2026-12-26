using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Api.Auth;

public sealed class SessionValidationService
{
    private readonly TeleNexusDbContext _dbContext;

    public SessionValidationService(
        TeleNexusDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> IsValidAsync(
        ClaimsPrincipal? principal,
        CancellationToken cancellationToken = default)
    {
        if (principal is null)
        {
            return false;
        }

        var subject = principal.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        var sessionClaim = principal.FindFirst("sid")?.Value;

        if (!Guid.TryParse(subject, out var userId) ||
            !Guid.TryParse(sessionClaim, out var sessionId))
        {
            return false;
        }

        var now = DateTime.UtcNow;

        // Verify the session and its associated user.
        var isSessionValid = await
            (
                from session in _dbContext.AuthSessions
                    .AsNoTracking()

                join user in _dbContext.Users
                    .AsNoTracking()

                    on session.UserId equals user.Id

                where session.Id == sessionId
                    && session.UserId == userId
                    && session.RevokedAtUtc == null
                    && session.ExpiresAtUtc > now
                    && user.IsActive
                    && !user.TwoFactorEnabled
                    && session.SecurityStamp != ""
                    && session.SecurityStamp == user.SecurityStamp

                select session.Id
            )
            .AnyAsync(cancellationToken);

        if (!isSessionValid)
        {
            return false;
        }

        // Retrieve the user's currently assigned roles.
        var currentRoles = await
            (
                from userRole in _dbContext.UserRoles
                    .AsNoTracking()

                join role in _dbContext.Roles
                    .AsNoTracking()

                    on userRole.RoleId equals role.Id

                where userRole.UserId == userId
                    && role.Name != null

                select role.Name!
            )
            .ToListAsync(cancellationToken);

        var tokenRoles = principal
            .FindAll("role")
            .Select(claim => claim.Value);

        var currentRoleSet = new HashSet<string>(
            currentRoles,
            StringComparer.Ordinal);

        // Reject tokens containing outdated role assignments.
        return currentRoleSet.SetEquals(tokenRoles);
    }
}