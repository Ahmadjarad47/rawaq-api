using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Commands.SuspendUser;

internal sealed class SuspendUserCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, UserGuards guards, SessionRevoker revoker, IAuditTrail audit)
    : ICommandHandler<SuspendUserCommand, UserDetail>
{
    public async ValueTask<Result<UserDetail>> Handle(SuspendUserCommand command, CancellationToken cancellationToken)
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

        if (guards.EnsureNotSelf(user.Id) is { IsFailure: true } self)
        {
            return self.Error;
        }

        if (await guards.EnsureNotLastActiveOwnerAsync(user, cancellationToken) is { IsFailure: true } last)
        {
            return last.Error;
        }

        user.Suspend(command.Reason);
        await revoker.RevokeAllAsync(user.Id, SessionRevokeReason.UserSuspended, null, cancellationToken);
        audit.Security("user.suspend", user.Name, $"إيقاف المستخدم: {user.StatusReason}");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDetail();
    }
}
