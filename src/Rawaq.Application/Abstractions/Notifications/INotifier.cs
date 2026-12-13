namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>Adds internal notifications for the staff (spec 18, contract 2.1).</summary>
public interface INotifier
{
    /// <summary>
    /// Adds the notification in the caller's transaction (no <c>SaveChanges</c>) and writes the outbox event that pushes it to the connected users who may see it.
    /// The same <see cref="NotificationDraft.DedupeKey"/> adds nothing. A draft without an audience or with an unknown permission is a programming error and throws.
    /// </summary>
    Task NotifyAsync(NotificationDraft draft, CancellationToken ct = default);
}
