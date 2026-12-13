using Rawaq.Domain.Operations;

namespace Rawaq.Application.Abstractions.Operations;

/// <summary>
/// A part that reacts when a delivery or an installation job is booked or edited (part 27). The create and update job handlers call every registered observer (<c>services.AddScoped&lt;IJobScheduleObserver, X&gt;()</c>)
/// after the job took its new day, window and team, <b>inside the caller's transaction and before it saves</b>: an observer adds its own entities and never calls <c>SaveChanges</c>. It is called on every
/// create and every update, also when nothing an observer cares about changed, so an observer must be idempotent (dedupe keys).
/// </summary>
public interface IJobScheduleObserver
{
    /// <param name="job">The tracked job with its new values.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    Task OnJobScheduledAsync(Job job, CancellationToken cancellationToken);
}
