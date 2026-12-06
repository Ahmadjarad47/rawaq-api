using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Sessions.Queries.GetSessions;

internal sealed class GetSessionsQueryHandler(IApplicationDbContext db, IUserContext userContext, IClock clock)
    : IQueryHandler<GetSessionsQuery, IReadOnlyList<SessionResponse>>
{
    private const int Limit = 500;

    public async ValueTask<Result<IReadOnlyList<SessionResponse>>> Handle(GetSessionsQuery query, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var sessions = db.Sessions.AsNoTracking().Where(s => s.RevokedAt == null && s.ExpiresAt > now);
        if (query.UserId is { } userId)
        {
            sessions = sessions.Where(s => s.UserId == userId);
        }

        var rows = await sessions
            .Join(db.Users.AsNoTracking(), s => s.UserId, u => u.Id, (s, u) => new { Session = s, UserName = u.Name })
            .OrderByDescending(x => x.Session.LastSeenAt)
            .Take(Limit)
            .Select(x => new SessionRow(
                x.Session.Id, x.Session.UserId, x.UserName, x.Session.Device, x.Session.Browser, x.Session.Ip, x.Session.Location,
                x.Session.StartedAt, x.Session.LastSeenAt, x.Session.ExpiresAt))
            .ToListAsync(cancellationToken);
        return rows.Select(r => r.ToResponse(userContext.SessionId)).ToList();
    }
}
