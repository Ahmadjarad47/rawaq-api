namespace Rawaq.Domain.Operations;

/// <summary>
/// The idempotency key of a technician app write (<c>operations.tech_requests</c>, spec 17 R6): the key the phone sent in <c>Idempotency-Key</c>, who sent it, the operation and its target, and for a note
/// the note it made. Written in the same transaction as the write, so either both are there or neither. Kept 30 days (R13).
/// </summary>
public sealed class TechRequest
{
    public TechRequest(Guid key, Guid userId, string operation, Guid targetId, Guid? resultId, DateTimeOffset at)
    {
        if (!TechOperations.All.Contains(operation))
        {
            throw new ArgumentException($"Unknown technician operation '{operation}'.", nameof(operation));
        }

        Key = key;
        UserId = userId;
        Operation = operation;
        TargetId = targetId;
        ResultId = resultId;
        CreatedAt = at;
    }

    private TechRequest()
    {
    }

    public Guid Key { get; private set; }

    public Guid UserId { get; private set; }

    public string Operation { get; private set; } = string.Empty;

    public Guid TargetId { get; private set; }

    public Guid? ResultId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>R6: the same key is a replay only from the same user, for the same operation on the same target.</summary>
    public bool Matches(Guid userId, string operation, Guid targetId) => UserId == userId && Operation == operation && TargetId == targetId;
}
