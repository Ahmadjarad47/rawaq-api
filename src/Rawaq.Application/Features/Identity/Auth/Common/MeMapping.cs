using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Common;

internal static class MeMapping
{
    /// <summary>Needs the user's role (with its permissions) and exceptions loaded.</summary>
    public static MeResponse ToMe(this User user, Guid? sessionId, IMfaPolicy mfaPolicy) => new(
        user.Id,
        user.Name,
        user.NameEn,
        user.Email,
        user.Phone,
        user.AvatarColor,
        user.Status,
        user.Role.ToSummary(),
        PermissionMask.Keys(user.Mask),
        user.MustChangePassword,
        user.MfaEnabled,
        mfaPolicy.Enforced && user.MfaMandatory,
        sessionId);

    public static RoleSummary ToSummary(this Role role) => new(role.Id, role.Code, role.Name, role.NameEn, role.Color, role.IsSystem);
}
