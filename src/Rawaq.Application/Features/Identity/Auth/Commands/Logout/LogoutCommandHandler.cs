using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Commands.Logout;

internal sealed class LogoutCommandHandler(
    IApplicationDbContext db, IUnitOfWork unitOfWork, SessionRevoker revoker, IAuditTrail audit, IUserContext user)
    : ICommandHandler<LogoutCommand>
{
    public async ValueTask<Result> Handle(LogoutCommand command, CancellationToken cancellationToken)
    {
        if (user.SessionId is { } sessionId)
        {
            var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
            if (session is not null && await revoker.RevokeAsync(session, SessionRevokeReason.Logout, cancellationToken))
            {
                audit.Security("logout", user.UserName, "تسجيل خروج");
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }

        return Result.Success();
    }
}
