namespace Rawaq.Infrastructure.Persistence.Outbox;

/// <summary>A row of <c>outbox.messages</c>. Written in the business transaction, published to the Redis stream afterwards.</summary>
public sealed class OutboxMessage
{
    public Guid Id { get; init; }

    public required string Type { get; init; }

    /// <summary>JSON <c>ChangeNotification</c>.</summary>
    public required string Payload { get; init; }

    public DateTimeOffset OccurredAt { get; init; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public int Attempts { get; set; }

    public string? Error { get; set; }
}
