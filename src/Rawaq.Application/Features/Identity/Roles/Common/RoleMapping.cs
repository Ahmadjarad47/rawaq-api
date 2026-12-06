using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Roles.Common;

internal static class RoleMapping
{
    /// <summary>Needs the role permissions loaded.</summary>
    public static RoleResponse ToResponse(this Role role, int memberCount) => new(
        role.Id,
        role.Code,
        role.Name,
        role.NameEn,
        role.Description,
        role.Color,
        role.IsSystem,
        role.PermissionKeys,
        memberCount,
        role.Version,
        role.CreatedAt,
        role.UpdatedAt);

    public static Task<int> CountMembersAsync(this IApplicationDbContext db, Guid roleId, CancellationToken cancellationToken) =>
        db.Users.CountAsync(u => u.RoleId == roleId && u.DeletedAt == null, cancellationToken);

    /// <summary>Is another role (not <paramref name="exceptId"/>) already called this? Names are unique ignoring case (R6).</summary>
    public static Task<bool> NameTakenAsync(this IApplicationDbContext db, string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        var key = name.Trim().ToLowerInvariant();
        return db.Roles.AnyAsync(r => EF.Property<string>(r, "NameKey") == key && r.Id != exceptId, cancellationToken);
    }
}
