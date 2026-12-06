using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.SetForcePasswordChange;

internal sealed class SetForcePasswordChangeCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IAuditTrail audit)
    : ICommandHandler<SetForcePasswordChangeCommand, UserDetail>
{
    public async ValueTask<Result<UserDetail>> Handle(SetForcePasswordChangeCommand command, CancellationToken cancellationToken)
    {
        var loaded = await db.LoadForUpdateAsync(command.Id, command.ExpectedVersion, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var user = loaded.Value;
        user.SetMustChangePassword(command.Value);
        audit.Security("password.force", user.Name, command.Value ? "إجبار تغيير كلمة السر عند الدخول" : "إلغاء إجبار تغيير كلمة السر");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDetail();
    }
}
