using Rawaq.Domain.Crm;

namespace Rawaq.Application.Abstractions.Activity;

/// <summary>
/// The only way an activity line is written (spec 04 R8). It adds the line to the context <b>without saving</b>: the caller's own
/// <c>SaveChangesAsync</c> (inside its <c>ITransactionalCommand</c>) commits the line with the operation, so a failed operation leaves nothing
/// behind. The actor comes from the user context (null for an anonymous visitor and background jobs), the time from <c>IClock</c>.
/// </summary>
public interface IActivityLog
{
    void Write(ActivityKind kind, ActivityText text, ActivitySubject? subject = null);
}
