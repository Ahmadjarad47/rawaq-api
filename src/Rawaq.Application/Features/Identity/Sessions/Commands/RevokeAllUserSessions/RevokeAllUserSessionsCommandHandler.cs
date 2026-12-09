using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Sessions.Commands.RevokeAllUserSessions;

internal sealed class RevokeAllUserSessionsCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, SessionRevoker revoker, IAuditTrail audit, IUserContext userContext, UserGuards guards)
    : ICommandHandler<RevokeAllUserSessionsCommand, RevokedSessionsResponse>
{
    public async ValueTask<Result<RevokedSessionsResponse>> Handle(RevokeAllUserSessionsCommand command, CancellationToken cancellationToken)
    {
        var target = await db.Users.WithAccess().AsNoTracking().FirstOrDefaultAsync(u => u.Id == command.UserId && u.DeletedAt == null, cancellationToken);
        if (target is null)
        {
            return UserErrors.NotFound;
        }

        if (await guards.EnsureCanManageAsync(target, cancellationToken) is { IsFailure: true } cannotManage)
        {
            return cannotManage.Error;
        }

        var name = target.Name;

        // Another user: end everything (one event tells them to sign out). Yourself: keep the session you are using.
        var keep = command.UserId == userContext.UserId ? userContext.SessionId : null;
        var revoked = await revoker.RevokeAllAsync(command.UserId, SessionRevokeReason.Admin, keep, cancellationToken);
        audit.Security("session.revoke", name, $"إنهاء كل الجلسات النشطة ({revoked})");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new RevokedSessionsResponse(revoked);
    }
}
