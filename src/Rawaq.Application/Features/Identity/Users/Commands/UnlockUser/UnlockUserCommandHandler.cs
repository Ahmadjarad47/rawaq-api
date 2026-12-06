using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.UnlockUser;

internal sealed class UnlockUserCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IAuditTrail audit)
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
        if (user.Unlock() is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        audit.Security("user.unlock", user.Name, "فك قفل الحساب");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDetail();
    }
}
