using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Roles.Common;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Roles.Commands.UpdateRole;

internal sealed class UpdateRoleCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    UserGuards guards,
    IAuditTrail audit,
    IAccessService access,
    IAfterCommit afterCommit,
    IClock clock) : ICommandHandler<UpdateRoleCommand, RoleResponse>
{
    public async ValueTask<Result<RoleResponse>> Handle(UpdateRoleCommand command, CancellationToken cancellationToken)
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

        if (await db.NameTakenAsync(command.Name, role.Id, cancellationToken))
        {
            return RoleErrors.NameTaken;
        }

        // R11: only what this change adds has to be within the caller own permissions (taking permissions away is always fine).
        var added = PermissionMask.Beyond(PermissionMask.From(command.Permissions), role.Mask);
        if (!role.IsSystem && await guards.EnsureWithinOwnPermissionsAsync(added, cancellationToken) is { IsFailure: true } beyond)
        {
            return beyond.Error;
        }

        var before = role.PermissionKeys.Count;
        if (role.SetPermissions(command.Permissions) is { IsFailure: true } locked)
        {
            return locked.Error;
        }

        role.UpdateDetails(command.Name, command.NameEn ?? string.Empty, command.Description ?? string.Empty, command.Color);
        role.Touch(clock.UtcNow, guards.ActorId);

        audit.Security(
            "role.update",
            role.Name,
            before == role.PermissionKeys.Count ? "تحديث بيانات الدور" : $"تحديث صلاحيات الدور ({before} إلى {role.PermissionKeys.Count})");
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Every cached access entry may hold this role: drop them all at once (after the commit).
        afterCommit.Run(() => access.BumpGenerationAsync(CancellationToken.None));
        return role.ToResponse(await db.CountMembersAsync(role.Id, cancellationToken));
    }
}
