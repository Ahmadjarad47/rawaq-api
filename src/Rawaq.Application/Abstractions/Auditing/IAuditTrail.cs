namespace Rawaq.Application.Abstractions.Auditing;

/// <summary>Explicit security events for <c>public.audit_log</c>; written with the caller's next save, in its transaction.</summary>
public interface IAuditTrail
{
    void Security(string action, string? target = null, string? details = null, Guid? actorId = null, string? actorName = null);
}
