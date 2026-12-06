using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.ActivateUser;

internal sealed class ActivateUserCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IAuditTrail audit)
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
        if (user.Activate() is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        audit.Security("user.activate", user.Name, "تفعيل الحساب");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDetail();
    }
}
