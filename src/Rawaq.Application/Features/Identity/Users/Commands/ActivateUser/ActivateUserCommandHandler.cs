using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.ActivateUser;

internal sealed class ActivateUserCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, UserGuards guards, IAuditTrail audit)
    : ICommandHandler<ActivateUserCommand, UserDetail>
{
    public async ValueTask<Result<UserDetail>> Handle(ActivateUserCommand command, CancellationToken cancellationToken)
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

        if (user.Activate() is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        audit.Security("user.activate", user.Name, "تفعيل الحساب");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDetail();
    }
}
