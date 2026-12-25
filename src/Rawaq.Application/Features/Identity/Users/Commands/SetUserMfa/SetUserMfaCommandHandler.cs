using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Commands.SetUserMfa;

internal sealed class SetUserMfaCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, UserGuards guards, IAuditTrail audit)
    : ICommandHandler<SetUserMfaCommand, UserDetail>
{
    public async ValueTask<Result<UserDetail>> Handle(SetUserMfaCommand command, CancellationToken cancellationToken)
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

        if (command.Enabled)
        {
            user.RequireMfa();
            audit.Security("mfa.require", user.Name, "إلزام بالتحقق بخطوتين");
        }
        else
        {
            if (!guards.EnsureNotSelf(user.Id).IsSuccess)
            {
                return AuthErrors.MfaOwnReset;
            }

            user.ResetMfa();
            audit.Security("mfa.reset", user.Name, "إعادة ضبط التحقق بخطوتين");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDetail();
    }
}
