using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Sessions.Commands.RevokeSession;

internal sealed class RevokeSessionCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, SessionRevoker revoker, IAuditTrail audit, IUserContext userContext, UserGuards guards)
    : ICommandHandler<RevokeSessionCommand>
{
    public async ValueTask<Result> Handle(RevokeSessionCommand command, CancellationToken cancellationToken)
    {
        if (command.SessionId == userContext.SessionId)
        {
            return SessionErrors.CannotRevokeCurrent;
        }

        var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == command.SessionId && s.RevokedAt == null, cancellationToken);
        if (session is null)
        {
            return SessionErrors.NotFound;
        }

        var target = await db.Users.WithAccess().AsNoTracking().FirstOrDefaultAsync(u => u.Id == session.UserId, cancellationToken);
        if (target is not null && await guards.EnsureCanManageAsync(target, cancellationToken) is { IsFailure: true } cannotManage)
        {
            return cannotManage.Error;
        }

        var owner = target?.Name;
        await revoker.RevokeAsync(session, SessionRevokeReason.Admin, cancellationToken);
        audit.Security("session.revoke", owner, $"إنهاء جلسة نشطة ({session.Device} / {session.Browser})");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
