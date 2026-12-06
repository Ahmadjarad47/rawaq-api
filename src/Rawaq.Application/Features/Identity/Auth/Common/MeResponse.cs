using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Common;

/// <summary>The signed-in user: profile, role and the full effective permission list (never inside the token).</summary>
public sealed record MeResponse(
    Guid Id,
    string Name,
    string NameEn,
    string Email,
    string Phone,
    string AvatarColor,
    UserStatus Status,
    RoleSummary Role,
    IReadOnlyList<string> Permissions,
    bool MustChangePassword,
    bool MfaEnabled,
    Guid? SessionId);
