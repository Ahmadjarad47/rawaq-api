using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Commands.SetPermissionOverride;

internal sealed class SetPermissionOverrideCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, UserGuards guards, IAuditTrail audit, IClock clock)
    : ICommandHandler<SetPermissionOverrideCommand, UserDetail>
{
    public async ValueTask<Result<UserDetail>> Handle(SetPermissionOverrideCommand command, CancellationToken cancellationToken)
    {
        var loaded = await db.LoadForUpdateAsync(command.Id, command.ExpectedVersion, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var user = loaded.Value;
        if (await guards.EnsureCanManageAsync(user, cancellationToken) is { IsFailure: true } cannotManage)
        {
            return cannotManage.Error;
        }


        // R11: an allow can only hand out what the caller holds.
        if (command.State == OverrideState.Allow
            && await guards.EnsureWithinOwnPermissionsAsync(PermissionMask.Of(command.Permission), cancellationToken) is { IsFailure: true } beyond)
        {
            return beyond.Error;
        }

        if (user.SetOverride(command.Permission, command.State) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        // The exception rows are children: touching the user moves its ETag and writes the audit row.
        user.Touch(clock.UtcNow, guards.ActorId);
        var label = command.State switch
        {
            OverrideState.Allow => "سماح",
            OverrideState.Deny => "منع",
            _ => "وراثة من الدور",
        };
        audit.Security("perm.override", user.Name, $"تعديل صلاحية فردية: {command.Permission} = {label}");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDetail();
    }
}
