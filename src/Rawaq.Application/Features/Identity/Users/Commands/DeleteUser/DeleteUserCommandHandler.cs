using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Commands.DeleteUser;

internal sealed class DeleteUserCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, UserGuards guards, SessionRevoker revoker, IAuditTrail audit, IClock clock)
    : ICommandHandler<DeleteUserCommand>
{
    public async ValueTask<Result> Handle(DeleteUserCommand command, CancellationToken cancellationToken)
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

        user.Archive(clock.UtcNow);
        await revoker.RevokeAllAsync(user.Id, SessionRevokeReason.UserDeleted, null, cancellationToken);
        audit.Security("user.delete", user.Name, "أرشفة المستخدم");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
