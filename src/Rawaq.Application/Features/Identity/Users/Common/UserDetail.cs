using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Common;

/// <summary>A user with exceptions and the resulting permission list. <c>Overrides</c> maps permission to allow (true) or deny (false).</summary>
public sealed record UserDetail(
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
    uint Version,
    IReadOnlyDictionary<string, bool> Overrides,
    IReadOnlyList<string> EffectivePermissions)
    : UserListItem(
        Id, Name, NameEn, Email, Phone, AvatarColor, RoleId, RoleCode, Status, StatusReason, Department, JobTitle, Notes,
        MfaEnabled, MfaRequired, FailedLogins, MustChangePassword, LastLoginAt, CreatedAt, Version);
