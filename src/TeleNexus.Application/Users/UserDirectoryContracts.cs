using System.ComponentModel.DataAnnotations;

namespace TeleNexus.Application.Users;

public sealed class UserDirectoryQuery
{
    [StringLength(150)]
    public string? Search { get; set; }

    [StringLength(50)]
    public string? Role { get; set; }

    public bool? IsActive { get; set; }

    [Range(1, 100000)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}

public sealed record UserDirectoryItem(
    Guid Id,
    string? Email,
    string DisplayName,
    bool IsActive,
    bool EmailConfirmed,
    DateTime CreatedAtUtc,
    DateTime? LastLoginAtUtc,
    IReadOnlyList<string> Roles
);

public sealed record UserDirectoryPage(
    IReadOnlyList<UserDirectoryItem> Items,
    int Page,
    int PageSize,
    int TotalCount
)
{
    public int TotalPages =>
        (int)Math.Ceiling(
            TotalCount / (double)PageSize
        );
}

public sealed record UserManagementActor(
    Guid Id,
    Guid? SessionId
);

public sealed class CreateUserRequest
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string DisplayName { get; set; } = string.Empty;

    [Required]
    [StringLength(256, MinimumLength = 15)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [MinLength(1)]
    public IReadOnlyList<string> Roles { get; set; } =
        Array.Empty<string>();
}

public sealed class UpdateUserRequest
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class ReplaceUserRolesRequest
{
    [Required]
    [MinLength(1)]
    public IReadOnlyList<string> Roles { get; set; } =
        Array.Empty<string>();
}

public sealed class SetUserActiveRequest
{
    public bool IsActive { get; set; }
}

public sealed class ResetUserPasswordRequest
{
    [Required]
    [StringLength(256, MinimumLength = 15)]
    public string NewPassword { get; set; } = string.Empty;
}

public sealed record UserSessionItem(
    Guid Id,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? RevokedAtUtc,
    bool IsExpired,
    bool IsCurrent
);

public enum UserManagementErrorKind
{
    InvalidRequest,
    NotFound,
    Conflict,
    ProtectedOperation
}

public sealed class UserManagementException
    : Exception
{
    public UserManagementException(
        UserManagementErrorKind kind,
        string message)
        : base(message)
    {
        Kind = kind;
    }

    public UserManagementErrorKind Kind { get; }
}