using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Common;

/// <summary>
/// The rules that protect the people who run the system (R9 last active owner, R10 self, R11 nobody grants beyond their own
/// permissions). Scoped: shares the caller of the request. Runs inside the command transaction (R9 takes an advisory lock).
/// </summary>
internal sealed class UserGuards(IApplicationDbContext db, IDbLocks locks, IUserContext userContext, IAccessService access)
{
    public const string OwnersLock = "identity:owners";

    public Guid ActorId => userContext.UserId ?? throw new InvalidOperationException("The request has no signed-in user.");

    /// <summary>R10.</summary>
    public Result EnsureNotSelf(Guid targetId) => targetId == userContext.UserId ? UserErrors.CannotTargetSelf : Result.Success();

    /// <summary>
    /// R9: stopping, archiving or demoting the last active owner is refused. The lock serialises two requests that would each
    /// take away "the other" owner, and the count is read after it so the second one sees the first one's result.
    /// </summary>
    public async Task<Result> EnsureNotLastActiveOwnerAsync(User target, CancellationToken cancellationToken)
    {
        if (!target.IsActiveOwner)
        {
            return Result.Success();
        }

        await locks.AcquireAsync(OwnersLock, cancellationToken);
        var others = await db.Users.CountAsync(
            u => u.Id != target.Id && u.DeletedAt == null && u.Status == UserStatus.Active && u.Role.IsSystem, cancellationToken);
        return others == 0 ? UserErrors.LastActiveOwner : Result.Success();
    }

    /// <summary>
    /// R24: acting on ANOTHER user (reset, suspend, unlock, delete, edit ...) needs at least their permissions: a non-owner never
    /// touches an owner, and nobody touches a user holding a permission they lack. Acting on yourself is not restricted here.
    /// Needs the target's role, permissions and exceptions loaded.
    /// </summary>
    public async Task<Result> EnsureCanManageAsync(User target, CancellationToken cancellationToken)
    {
        if (target.Id == userContext.UserId)
        {
            return Result.Success();
        }

        var actorIsOwner = await db.Users.AsNoTracking().AnyAsync(u => u.Id == ActorId && u.Role.IsSystem, cancellationToken);
        if (actorIsOwner)
        {
            return Result.Success();
        }

        if (target.Role.IsSystem)
        {
            return IdentityErrors.CannotManageUser;
        }

        var held = (await access.GetAsync(ActorId, cancellationToken))?.Mask ?? UInt128.Zero;
        return PermissionMask.Beyond(target.Mask, held) == UInt128.Zero ? Result.Success() : IdentityErrors.CannotManageUser;
    }

    /// <summary>R11: every permission in <paramref name="requested"/> must be one the caller holds (the system role holds all).</summary>
    public async Task<Result> EnsureWithinOwnPermissionsAsync(UInt128 requested, CancellationToken cancellationToken)
    {
        var held = (await access.GetAsync(ActorId, cancellationToken))?.Mask ?? UInt128.Zero;
        var beyond = PermissionMask.Beyond(requested, held);
        return beyond == UInt128.Zero ? Result.Success() : IdentityErrors.BeyondOwnPermissions(PermissionMask.Keys(beyond));
    }

    public async Task<bool> HasPermissionAsync(string permission, CancellationToken cancellationToken) =>
        (await access.GetAsync(ActorId, cancellationToken))?.Has(permission) == true;
}
