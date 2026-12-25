using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Common;

/// <summary>A user as the list shows it (no password data, no per-permission details). <c>Version</c> is the ETag value.</summary>
public record UserListItem(
    Guid Id,
    string Name,
    string NameEn,
    string Email,
    string Phone,
    string AvatarColor,
    Guid RoleId,
    string RoleCode,
    UserStatus Status,
    string? StatusReason,
    string Department,
    string JobTitle,
    string? Notes,
    bool MfaEnabled,
    bool MfaRequired,
    short FailedLogins,
    bool MustChangePassword,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset CreatedAt,
    uint Version);
