using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Crm;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Crm;

/// <summary>
/// <see cref="IActivityLog"/>: adds the line to the context and leaves the saving to the caller, so it commits (or rolls back) with the operation.
/// The interceptors then write the <c>activities</c> event and drop the cache tag in the same save.
/// </summary>
public sealed class ActivityLog(ApplicationDbContext db, IUserContext user, IClock clock) : IActivityLog
{
    public void Write(ActivityKind kind, ActivityText text, ActivitySubject? subject = null) =>
        db.Activities.Add(Activity.Create(
            clock.UtcNow, kind, text.Ar, text.En, subject?.Ref, subject?.Topic, subject?.EntityId, user.UserId));
}
