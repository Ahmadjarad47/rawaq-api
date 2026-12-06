using System.Net;

namespace Rawaq.Infrastructure.Persistence.Auditing;

/// <summary>
/// One row of <c>public.audit_log</c>, written by the server only and never edited or deleted.
/// <c>data</c> rows come from <see cref="AuditLogInterceptor"/>, <c>security</c> rows from <c>IAuditTrail</c>.
/// </summary>
public sealed class AuditLogEntry
{
    public const string DataCategory = "data";
    public const string SecurityCategory = "security";

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public DateTimeOffset At { get; init; }

    public required string Category { get; init; }

    public required string Action { get; init; }

    public Guid? ActorId { get; init; }

    public string? ActorName { get; init; }

    /// <summary>Table the record lives in, schema qualified (for example <c>crm.customers</c>).</summary>
    public string? Entity { get; init; }

    public Guid? EntityId { get; init; }

    public string? Target { get; init; }

    public string? Details { get; init; }

    /// <summary>JSON of the values before the change (null for an insert).</summary>
    public string? Before { get; init; }

    /// <summary>JSON of the values after the change (null for a delete).</summary>
    public string? After { get; init; }

    public IPAddress? Ip { get; init; }

    public string? TraceId { get; init; }
}
