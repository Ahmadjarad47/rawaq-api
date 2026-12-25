using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Common;

/// <summary>The signed-in user: profile, role and the full effective permission list (never inside the token). <c>MfaMandatory</c> without <c>MfaEnabled</c>: everything but linking an app answers 403.</summary>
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
    bool MfaMandatory,
    Guid? SessionId);
