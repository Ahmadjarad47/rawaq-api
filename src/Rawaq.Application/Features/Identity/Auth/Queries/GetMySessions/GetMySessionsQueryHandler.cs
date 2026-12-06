using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Queries.GetMySessions;

internal sealed class GetMySessionsQueryHandler(IApplicationDbContext db, IUserContext userContext, IClock clock)
    : IQueryHandler<GetMySessionsQuery, IReadOnlyList<SessionResponse>>
{
    public async ValueTask<Result<IReadOnlyList<SessionResponse>>> Handle(GetMySessionsQuery query, CancellationToken cancellationToken)
    {
        if (userContext.UserId is not { } userId)
        {
            return UserErrors.NotFound;
        }

        var now = clock.UtcNow;
        var name = userContext.UserName ?? string.Empty;
        var rows = await db.Sessions.AsNoTracking()
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.LastSeenAt)
            .Select(s => new SessionRow(s.Id, s.UserId, name, s.Device, s.Browser, s.Ip, s.Location, s.StartedAt, s.LastSeenAt, s.ExpiresAt))
            .ToListAsync(cancellationToken);
        return rows.Select(r => r.ToResponse(userContext.SessionId)).ToList();
    }
}
