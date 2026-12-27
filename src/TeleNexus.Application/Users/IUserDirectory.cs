namespace TeleNexus.Application.Users;

public interface IUserDirectory
{
    Task<UserDirectoryPage> GetUsersAsync(
        UserDirectoryQuery query,
        CancellationToken cancellationToken = default
    );

    Task<UserDirectoryItem?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<string>> GetRolesAsync(
        CancellationToken cancellationToken = default
    );

    Task<UserDirectoryItem> CreateAsync(
        CreateUserRequest request,
        UserManagementActor actor,
        CancellationToken cancellationToken = default
    );

    Task<UserDirectoryItem> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        UserManagementActor actor,
        CancellationToken cancellationToken = default
    );

    Task<UserDirectoryItem> ReplaceRolesAsync(
        Guid id,
        ReplaceUserRolesRequest request,
        UserManagementActor actor,
        CancellationToken cancellationToken = default
    );

    Task<UserDirectoryItem> SetActiveAsync(
        Guid id,
        SetUserActiveRequest request,
        UserManagementActor actor,
        CancellationToken cancellationToken = default
    );

    Task ResetPasswordAsync(
        Guid id,
        ResetUserPasswordRequest request,
        UserManagementActor actor,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<UserSessionItem>> GetSessionsAsync(
        Guid id,
        UserManagementActor actor,
        CancellationToken cancellationToken = default
    );

    Task RevokeSessionAsync(
        Guid id,
        Guid sessionId,
        UserManagementActor actor,
        CancellationToken cancellationToken = default
    );

    Task RevokeAllSessionsAsync(
        Guid id,
        UserManagementActor actor,
        CancellationToken cancellationToken = default
    );
}