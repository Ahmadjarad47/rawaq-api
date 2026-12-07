using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.UnlockUser;

internal sealed class UnlockUserCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, UserGuards guards, IAuditTrail audit, IClock clock)
    : ICommandHandler<UnlockUserCommand, UserDetail>
{
    public async ValueTask<Result<UserDetail>> Handle(UnlockUserCommand command, CancellationToken cancellationToken)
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

        if (user.Unlock(clock.UtcNow) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        audit.Security("user.unlock", user.Name, "فك قفل الحساب");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDetail();
    }
}
