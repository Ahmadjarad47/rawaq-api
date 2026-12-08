namespace Rawaq.Application.Abstractions.Auditing;

/// <summary>Explicit events for <c>public.audit_log</c>; written with the caller's next save, in its transaction.</summary>
public interface IAuditTrail
{
    void Security(string action, string? target = null, string? details = null, Guid? actorId = null, string? actorName = null);

    /// <summary>
    /// A <c>data</c> row for an action the entity interceptor does not see (spec 11 R12: a question to the assistant). <paramref name="details"/> never carries user text.
    /// </summary>
    void Data(string action, string entity, Guid entityId, string? details, Guid? actorId = null, string? actorName = null);
}
