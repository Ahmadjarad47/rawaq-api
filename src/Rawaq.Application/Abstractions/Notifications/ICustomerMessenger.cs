namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>Queues messages to customers (spec 18, contract 2.1).</summary>
public interface ICustomerMessenger
{
    /// <summary>
    /// Renders the template once (a frozen snapshot, R8) and adds the message in the caller's transaction (no <c>SaveChanges</c>). The same <see cref="CustomerMessageDraft.DedupeKey"/>
    /// returns <see cref="QueueOutcome.Duplicate"/> with the old message. An unknown template code is a programming error and throws.
    /// </summary>
    Task<QueueResult> QueueAsync(CustomerMessageDraft draft, CancellationToken ct = default);

    /// <summary>What <see cref="QueueAsync"/> would do now, with the rendered text; adds nothing.</summary>
    Task<MessagePreview> PreviewAsync(CustomerMessageDraft draft, CancellationToken ct = default);
}
