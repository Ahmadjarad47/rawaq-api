namespace Rawaq.Infrastructure.Outbox;

/// <summary>One unprocessed <c>outbox.messages</c> row.</summary>
public sealed record OutboxRow(Guid Id, string Type, string Payload, DateTimeOffset OccurredAt);

/// <summary>Publishes outbox rows to the Redis stream. Tests replace it to inject failures.</summary>
public interface IStreamPublisher
{
    /// <summary>Appends every row to the stream (one pipeline). Throws when any append fails.</summary>
    Task PublishAsync(IReadOnlyList<OutboxRow> rows, CancellationToken cancellationToken);
}
