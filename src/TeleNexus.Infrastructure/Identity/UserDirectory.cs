using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Users;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Infrastructure.Identity;

public sealed class UserDirectory : IUserDirectory
{
    private const long AdministratorSafetyLockKey =
        0x54454C454E455855L;

    private readonly TeleNexusDbContext _dbContext;

    private readonly UserManager<ApplicationUser> _userManager;

    private readonly RoleManager<IdentityRole<Guid>> _roleManager;

    public UserDirectory(
        TeleNexusDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<UserDirectoryPage> GetUsersAsync(
        UserDirectoryQuery query,
        CancellationToken cancellationToken = default)
    {
        var users = _dbContext.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search
                .Trim()
                .ToLowerInvariant();

            users = users.Where(user =>
                user.DisplayName
                    .ToLower()
                    .Contains(search)
                ||
                (
                    user.Email != null
                    &&
                    user.Email
                        .ToLower()
                        .Contains(search)
                ));
        }

        if (query.IsActive.HasValue)
        {
            var isActive = query.IsActive.Value;

            users = users.Where(user =>
                user.IsActive == isActive);
        }

        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var normalizedRole = query.Role
                .Trim()
                .ToUpperInvariant();

            var matchingUserIds =
                from membership in _dbContext.UserRoles
                    .AsNoTracking()

                join role in _dbContext.Roles
                    .AsNoTracking()

                on membership.RoleId equals role.Id

                where role.NormalizedName ==
                    normalizedRole

                select membership.UserId;

            users = users.Where(user =>
                matchingUserIds.Contains(user.Id));
        }

        var totalCount = await users.CountAsync(
            cancellationToken);

        var rows = await SelectUserRows(
                users
                    .OrderBy(user => user.DisplayName)
                    .ThenBy(user => user.Id)
                    .Skip(
                        (query.Page - 1) *
                        query.PageSize
                    )
                    .Take(query.PageSize)
            )
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return new UserDirectoryPage(
                Array.Empty<UserDirectoryItem>(),
                query.Page,
                query.PageSize,
                totalCount
            );
        }

        var userIds = rows
            .Select(row => row.Id)
            .ToArray();

        var roles = await GetRolesByUserAsync(
            userIds,
            cancellationToken
        );

        var items = rows
            .Select(row => ToDto(
                row,
                roles[row.Id].ToArray()
            ))
            .ToArray();

        return new UserDirectoryPage(
            items,
            query.Page,
            query.PageSize,
            totalCount
        );
    }

    public async Task<UserDirectoryItem?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var row = await SelectUserRows(
                _dbContext.Users
                    .AsNoTracking()
                    .Where(user => user.Id == id)
            )
            .SingleOrDefaultAsync(
                cancellationToken
            );

        if (row is null)
        {
            return null;
        }

        var roles = await GetRolesByUserAsync(
            new[] { id },
            cancellationToken
        );

        return ToDto(
            row,
            roles[id].ToArray()
        );
    }

    public async Task<IReadOnlyList<string>> GetRolesAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Roles
            .AsNoTracking()
            .Where(role => role.Name != null)
            .OrderBy(role => role.Name)
            .Select(role => role.Name!)
            .ToListAsync(cancellationToken);
    }

    public async Task<UserDirectoryItem> CreateAsync(
        CreateUserRequest request,
        UserManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        var roles = await ResolveRolesAsync(
            request.Roles,
            cancellationToken);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var email = request.Email.Trim();

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = request.DisplayName.Trim(),
            IsActive = true,
            EmailConfirmed = true,
            LockoutEnabled = true,
            TwoFactorEnabled = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        EnsureIdentitySucceeded(
            await _userManager.CreateAsync(
                user,
                request.Password),
            UserManagementErrorKind.InvalidRequest,
            "Unable to create the user.");

        EnsureIdentitySucceeded(
            await _userManager.AddToRolesAsync(
                user,
                roles),
            UserManagementErrorKind.Conflict,
            "Unable to assign the requested roles.");

        await RecordAuditAsync(
            actor,
            "UserCreated",
            user,
            JsonSerializer.Serialize(new
            {
                roles
            }),
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return await GetRequiredAsync(
            user.Id,
            cancellationToken);
    }

    public async Task<UserDirectoryItem> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        UserManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await FindRequiredAsync(
            id,
            cancellationToken);

        var email = request.Email.Trim();

        user.Email = email;
        user.UserName = email;
        user.DisplayName = request.DisplayName.Trim();

        EnsureIdentitySucceeded(
            await _userManager.UpdateAsync(user),
            UserManagementErrorKind.Conflict,
            "Unable to update the user.");

        await RecordAuditAsync(
            actor,
            "UserUpdated",
            user,
            JsonSerializer.Serialize(new
            {
                email,
                displayName = user.DisplayName
            }),
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return await GetRequiredAsync(
            id,
            cancellationToken);
    }

    public async Task<UserDirectoryItem> ReplaceRolesAsync(
        Guid id,
        ReplaceUserRolesRequest request,
        UserManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        var roles = await ResolveRolesAsync(
            request.Roles,
            cancellationToken);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        await AcquireAdministratorSafetyLockAsync(
            cancellationToken);

        var user = await FindRequiredAsync(
            id,
            cancellationToken);

        var currentRoles = await _userManager.GetRolesAsync(
            user);

        await EnsureSafeRoleChangeAsync(
            user,
            currentRoles,
            roles,
            actor,
            cancellationToken);

        if (currentRoles.Count > 0)
        {
            EnsureIdentitySucceeded(
                await _userManager.RemoveFromRolesAsync(
                    user,
                    currentRoles),
                UserManagementErrorKind.Conflict,
                "Unable to remove existing roles.");
        }

        EnsureIdentitySucceeded(
            await _userManager.AddToRolesAsync(
                user,
                roles),
            UserManagementErrorKind.Conflict,
            "Unable to assign the requested roles.");

        EnsureIdentitySucceeded(
            await _userManager.UpdateSecurityStampAsync(user),
            UserManagementErrorKind.Conflict,
            "Unable to invalidate existing sessions.");

        await RevokeSessionsForUserAsync(
            id,
            cancellationToken);

        await RecordAuditAsync(
            actor,
            "RolesChanged",
            user,
            JsonSerializer.Serialize(new
            {
                roles
            }),
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return await GetRequiredAsync(
            id,
            cancellationToken);
    }

    public async Task<UserDirectoryItem> SetActiveAsync(
        Guid id,
        SetUserActiveRequest request,
        UserManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        await AcquireAdministratorSafetyLockAsync(
            cancellationToken);

        var user = await FindRequiredAsync(
            id,
            cancellationToken);

        if (!request.IsActive &&
            id == actor.Id)
        {
            throw new UserManagementException(
                UserManagementErrorKind.ProtectedOperation,
                "You cannot deactivate your own account.");
        }

        if (!request.IsActive &&
            user.IsActive &&
            await IsLastActiveAdministratorAsync(
                user,
                cancellationToken))
        {
            throw new UserManagementException(
                UserManagementErrorKind.ProtectedOperation,
                "The last active system administrator cannot be deactivated.");
        }

        user.IsActive = request.IsActive;

        EnsureIdentitySucceeded(
            await _userManager.UpdateAsync(user),
            UserManagementErrorKind.Conflict,
            "Unable to update account status.");

        if (!request.IsActive)
        {
            EnsureIdentitySucceeded(
                await _userManager.UpdateSecurityStampAsync(
                    user),
                UserManagementErrorKind.Conflict,
                "Unable to invalidate existing sessions.");

            await RevokeSessionsForUserAsync(
                id,
                cancellationToken);
        }

        await RecordAuditAsync(
            actor,
            request.IsActive
                ? "AccountActivated"
                : "AccountDeactivated",
            user,
            JsonSerializer.Serialize(new
            {
                isActive = request.IsActive
            }),
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return await GetRequiredAsync(
            id,
            cancellationToken);
    }

    public async Task ResetPasswordAsync(
        Guid id,
        ResetUserPasswordRequest request,
        UserManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await FindRequiredAsync(
            id,
            cancellationToken);

        var resetToken =
            await _userManager.GeneratePasswordResetTokenAsync(
                user);

        EnsureIdentitySucceeded(
            await _userManager.ResetPasswordAsync(
                user,
                resetToken,
                request.NewPassword),
            UserManagementErrorKind.InvalidRequest,
            "The new password does not meet the security requirements.");

        await RevokeSessionsForUserAsync(
            id,
            cancellationToken);

        await RecordAuditAsync(
            actor,
            "PasswordReset",
            user,
            "{}",
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UserSessionItem>>
        GetSessionsAsync(
            Guid id,
            UserManagementActor actor,
            CancellationToken cancellationToken = default)
    {
        if (!await _dbContext.Users
                .AsNoTracking()
                .AnyAsync(
                    user => user.Id == id,
                    cancellationToken))
        {
            throw new UserManagementException(
                UserManagementErrorKind.NotFound,
                "User not found.");
        }

        return await _dbContext.AuthSessions
            .AsNoTracking()
            .Where(session => session.UserId == id)
            .OrderByDescending(session =>
                session.CreatedAtUtc)
            .Select(session => new UserSessionItem(
                session.Id,
                session.CreatedAtUtc,
                session.ExpiresAtUtc,
                session.RevokedAtUtc,
                session.ExpiresAtUtc <= DateTime.UtcNow,
                actor.SessionId.HasValue &&
                    session.Id == actor.SessionId.Value
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task RevokeSessionAsync(
        Guid id,
        Guid sessionId,
        UserManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await FindRequiredAsync(
            id,
            cancellationToken);

        if (id == actor.Id &&
            actor.SessionId == sessionId)
        {
            throw new UserManagementException(
                UserManagementErrorKind.ProtectedOperation,
                "Your current session cannot be revoked from this screen.");
        }

        var session = await _dbContext.AuthSessions
            .SingleOrDefaultAsync(
                item =>
                    item.Id == sessionId &&
                    item.UserId == id,
                cancellationToken);

        if (session is null)
        {
            throw new UserManagementException(
                UserManagementErrorKind.NotFound,
                "Authentication session not found.");
        }

        if (!session.RevokedAtUtc.HasValue)
        {
            session.RevokedAtUtc = DateTime.UtcNow;

            session.Version = Guid.NewGuid();

            await _dbContext.SaveChangesAsync(
                cancellationToken);
        }

        await RecordAuditAsync(
            actor,
            "SessionRevoked",
            user,
            JsonSerializer.Serialize(new
            {
                sessionId
            }),
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RevokeAllSessionsAsync(
        Guid id,
        UserManagementActor actor,
        CancellationToken cancellationToken = default)
    {
        if (id == actor.Id)
        {
            throw new UserManagementException(
                UserManagementErrorKind.ProtectedOperation,
                "You cannot revoke all of your own sessions from this screen.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await FindRequiredAsync(
            id,
            cancellationToken);

        await RevokeSessionsForUserAsync(
            id,
            cancellationToken);

        await RecordAuditAsync(
            actor,
            "AllSessionsRevoked",
            user,
            "{}",
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    private async Task EnsureSafeRoleChangeAsync(
        ApplicationUser user,
        IEnumerable<string> currentRoles,
        IEnumerable<string> requestedRoles,
        UserManagementActor actor,
        CancellationToken cancellationToken)
    {
        var currentlyAdministrator =
            currentRoles.Contains(
                RoleNames.SystemAdministrator,
                StringComparer.Ordinal);

        var remainsAdministrator =
            requestedRoles.Contains(
                RoleNames.SystemAdministrator,
                StringComparer.Ordinal);

        if (user.Id == actor.Id &&
            currentlyAdministrator &&
            !remainsAdministrator)
        {
            throw new UserManagementException(
                UserManagementErrorKind.ProtectedOperation,
                "You cannot remove your own administrator role.");
        }

        if (user.IsActive &&
            currentlyAdministrator &&
            !remainsAdministrator &&
            await IsLastActiveAdministratorAsync(
                user,
                cancellationToken))
        {
            throw new UserManagementException(
                UserManagementErrorKind.ProtectedOperation,
                "The last active system administrator cannot lose the administrator role.");
        }
    }

    private async Task<bool> IsLastActiveAdministratorAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        if (!await _userManager.IsInRoleAsync(
                user,
                RoleNames.SystemAdministrator))
        {
            return false;
        }

        var administrators =
            await _userManager.GetUsersInRoleAsync(
                RoleNames.SystemAdministrator);

        var activeAdministrators = administrators
            .Where(administrator =>
                administrator.IsActive)
            .ToArray();

        return activeAdministrators.Length == 1 &&
            activeAdministrators[0].Id == user.Id;
    }

    private async Task AcquireAdministratorSafetyLockAsync(
        CancellationToken cancellationToken)
    {
        if (!_dbContext.Database.IsNpgsql())
        {
            return;
        }

        await _dbContext.Database
            .ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({AdministratorSafetyLockKey})",
                cancellationToken);
    }

    private async Task<IReadOnlyList<string>> ResolveRolesAsync(
        IReadOnlyList<string> requestedRoles,
        CancellationToken cancellationToken)
    {
        var requested = requestedRoles
            .Where(role =>
                !string.IsNullOrWhiteSpace(role))
            .Select(role =>
                role.Trim())
            .Distinct(
                StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (requested.Length == 0)
        {
            throw new UserManagementException(
                UserManagementErrorKind.InvalidRequest,
                "At least one role is required.");
        }

        var resolved = new List<string>();

        foreach (var roleName in requested)
        {
            var role = await _roleManager.FindByNameAsync(
                roleName);

            if (role?.Name is null)
            {
                throw new UserManagementException(
                    UserManagementErrorKind.InvalidRequest,
                    $"Unknown role: {roleName}");
            }

            resolved.Add(role.Name);
        }

        return resolved;
    }

    private async Task RevokeSessionsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var sessions = await _dbContext.AuthSessions
            .Where(session =>
                session.UserId == userId &&
                session.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;

        foreach (var session in sessions)
        {
            session.RevokedAtUtc = now;
            session.Version = Guid.NewGuid();
        }

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    private async Task RecordAuditAsync(
        UserManagementActor actor,
        string action,
        ApplicationUser target,
        string details,
        CancellationToken cancellationToken)
    {
        _dbContext.AuditLogEntries.Add(
            new AuditLogEntry
            {
                Id = Guid.NewGuid(),
                OccurredAtUtc = DateTime.UtcNow,
                ActorUserId = actor.Id,
                Action = action,
                TargetUserId = target.Id,
                TargetEmail = target.Email,
                Details = details
            });

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    private async Task<ApplicationUser> FindRequiredAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(
            id.ToString());

        if (user is null)
        {
            throw new UserManagementException(
                UserManagementErrorKind.NotFound,
                "User not found.");
        }

        return user;
    }

    private async Task<UserDirectoryItem> GetRequiredAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var user = await GetByIdAsync(
            id,
            cancellationToken);

        if (user is null)
        {
            throw new UserManagementException(
                UserManagementErrorKind.NotFound,
                "User not found.");
        }

        return user;
    }

    private static void EnsureIdentitySucceeded(
        IdentityResult result,
        UserManagementErrorKind kind,
        string fallbackMessage)
    {
        if (result.Succeeded)
        {
            return;
        }

        var message = string.Join(
            " ",
            result.Errors
                .Select(error => error.Description)
                .Where(description =>
                    !string.IsNullOrWhiteSpace(description)));

        throw new UserManagementException(
            kind,
            string.IsNullOrWhiteSpace(message)
                ? fallbackMessage
                : message);
    }

    private async Task<ILookup<Guid, string>>
        GetRolesByUserAsync(
            Guid[] userIds,
            CancellationToken cancellationToken)
    {
        var roleRows = await (
            from membership in _dbContext.UserRoles
                .AsNoTracking()

            join role in _dbContext.Roles
                .AsNoTracking()

            on membership.RoleId equals role.Id

            where userIds.Contains(membership.UserId)
                && role.Name != null

            orderby role.Name

            select new
            {
                membership.UserId,
                RoleName = role.Name!
            }
        ).ToListAsync(cancellationToken);

        return roleRows.ToLookup(
            row => row.UserId,
            row => row.RoleName
        );
    }

    private static IQueryable<UserRow> SelectUserRows(
        IQueryable<ApplicationUser> users)
    {
        return users.Select(user => new UserRow(
            user.Id,
            user.Email,
            user.DisplayName,
            user.IsActive,
            user.EmailConfirmed,
            user.CreatedAtUtc,
            user.LastLoginAtUtc
        ));
    }

    private static UserDirectoryItem ToDto(
        UserRow row,
        IReadOnlyList<string> roles)
    {
        return new UserDirectoryItem(
            row.Id,
            row.Email,
            row.DisplayName,
            row.IsActive,
            row.EmailConfirmed,
            row.CreatedAtUtc,
            row.LastLoginAtUtc,
            roles
        );
    }

    private sealed record UserRow(
        Guid Id,
        string? Email,
        string DisplayName,
        bool IsActive,
        bool EmailConfirmed,
        DateTime CreatedAtUtc,
        DateTime? LastLoginAtUtc
    );
}
