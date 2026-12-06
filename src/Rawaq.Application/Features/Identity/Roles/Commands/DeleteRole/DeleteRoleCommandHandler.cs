using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Roles.Commands.DeleteRole;

internal sealed class DeleteRoleCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    UserGuards guards,
    IAuditTrail audit,
    IAccessService access,
    IAfterCommit afterCommit,
    IClock clock) : ICommandHandler<DeleteRoleCommand>
{
    public async ValueTask<Result> Handle(DeleteRoleCommand command, CancellationToken cancellationToken)
    {
        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == command.Id, cancellationToken);
        if (role is null)
        {
            return RoleErrors.NotFound;
        }

        if (!role.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (role.EnsureDeletable() is { IsFailure: true } locked)
        {
            return locked.Error;
        }

        // Archived users still point at the role (the foreign key restricts), so every holder has to move.
        var holders = await db.Users.Include(u => u.Role).Include(u => u.Overrides)
            .Where(u => u.RoleId == role.Id).ToListAsync(cancellationToken);
        if (holders.Count > 0)
        {
            var moved = await MoveAsync(command.ReassignTo, role, holders, cancellationToken);
            if (moved.IsFailure)
            {
                return moved.Error;
            }
        }

        db.Roles.Remove(role);
        audit.Security("role.delete", role.Name, holders.Count > 0 ? $"حذف الدور ونقل {holders.Count} مستخدم" : "حذف الدور");
        await unitOfWork.SaveChangesAsync(cancellationToken);

        afterCommit.Run(() => access.BumpGenerationAsync(CancellationToken.None));
        return Result.Success();
    }

    private async Task<Result> MoveAsync(Guid? reassignTo, Role role, List<User> holders, CancellationToken cancellationToken)
    {
        if (reassignTo is null)
        {
            return RoleErrors.ReassignRequired;
        }

        var target = reassignTo == role.Id
            ? null
            : await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == reassignTo, cancellationToken);
        if (target is null)
        {
            return RoleErrors.ReassignInvalid;
        }

        // R11: handing members this role hands them its permissions.
        if (await guards.EnsureWithinOwnPermissionsAsync(target.Mask, cancellationToken) is { IsFailure: true } beyond)
        {
            return beyond;
        }

        var now = clock.UtcNow;
        foreach (var holder in holders)
        {
            holder.ChangeRole(target);
            holder.Touch(now, guards.ActorId);
        }

        return Result.Success();
    }
}
