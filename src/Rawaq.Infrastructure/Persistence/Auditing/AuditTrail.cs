using Rawaq.Domain.Auditing;
using System.Diagnostics;
using System.Net;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Time;

namespace Rawaq.Infrastructure.Persistence.Auditing;

/// <summary><see cref="IAuditTrail"/>: adds a <c>security</c> row to the context; it is saved with the caller's next save.</summary>
public sealed class AuditTrail(ApplicationDbContext db, IUserContext user, IClock clock) : IAuditTrail
{
    public void Security(string action, string? target = null, string? details = null, Guid? actorId = null, string? actorName = null) =>
        db.AuditLog.Add(new AuditLogEntry
        {
            At = clock.UtcNow,
            Category = AuditLogEntry.SecurityCategory,
            Action = action,
            ActorId = actorId ?? user.UserId,
            ActorName = actorName ?? user.UserName,
            Target = target is { Length: > 200 } ? target[..200] : target,
            Details = details is { Length: > 1000 } ? details[..1000] : details,
            Ip = IPAddress.TryParse(user.IpAddress, out var ip) ? ip : null,
            TraceId = Activity.Current?.TraceId.ToString(),
        });

    public void Data(string action, string entity, Guid entityId, string? details, Guid? actorId = null, string? actorName = null) =>
        db.AuditLog.Add(new AuditLogEntry
        {
            At = clock.UtcNow,
            Category = AuditLogEntry.DataCategory,
            Action = action,
            ActorId = actorId ?? user.UserId,
            ActorName = actorName ?? user.UserName,
            Entity = entity,
            EntityId = entityId,
            Details = details is { Length: > 1000 } ? details[..1000] : details,
            Ip = IPAddress.TryParse(user.IpAddress, out var ip) ? ip : null,
            TraceId = Activity.Current?.TraceId.ToString(),
        });
}
