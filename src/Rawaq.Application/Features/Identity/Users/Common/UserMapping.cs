using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Common;

internal static class UserMapping
{
    /// <summary>SQL projection for lists (needs no includes).</summary>
    public static readonly Expression<Func<User, UserListItem>> ListItem = u => new UserListItem(
        u.Id, u.Name, u.NameEn, u.Email, u.Phone, u.AvatarColor, u.RoleId, u.Role.Code, u.Status, u.StatusReason, u.Department,
        u.JobTitle, u.Notes, u.MfaEnabled, u.MfaRequired, u.FailedLogins, u.MustChangePassword, u.LastLoginAt, u.CreatedAt, u.Version);

    /// <summary>Needs the role with its permissions and the exceptions loaded.</summary>
    public static UserDetail ToDetail(this User u) => new(
        u.Id, u.Name, u.NameEn, u.Email, u.Phone, u.AvatarColor, u.RoleId, u.Role.Code, u.Status, u.StatusReason, u.Department,
        u.JobTitle, u.Notes, u.MfaEnabled, u.MfaRequired, u.FailedLogins, u.MustChangePassword, u.LastLoginAt, u.CreatedAt, u.Version,
        u.OverrideMap,
        PermissionMask.Keys(u.Mask));

    public static IQueryable<User> WithAccess(this IQueryable<User> users) =>
        users.Include(u => u.Role).ThenInclude(r => r.Permissions).Include(u => u.Overrides);

    /// <summary>Loads a not archived user for a change: missing is 404, a stale <c>If-Match</c> version is 412.</summary>
    public static async Task<Result<User>> LoadForUpdateAsync(
        this IApplicationDbContext db, Guid id, uint expectedVersion, CancellationToken cancellationToken)
    {
        var user = await db.Users.WithAccess().FirstOrDefaultAsync(u => u.Id == id && u.DeletedAt == null, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        return user.HasVersion(expectedVersion) ? user : Error.StaleVersion;
    }
}
