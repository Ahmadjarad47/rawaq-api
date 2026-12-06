namespace Rawaq.Infrastructure.Events;

/// <summary>
/// What a reconnecting client missed. <see cref="Reset"/> means it cannot be replayed (the id was trimmed, malformed, or more than
/// 1000 events behind) and the client must refetch everything.
/// </summary>
public sealed record ReplayBatch(bool Reset, IReadOnlyList<StreamEvent> Events, StreamId? After);
