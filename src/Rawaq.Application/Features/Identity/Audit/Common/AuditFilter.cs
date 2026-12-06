using Rawaq.Domain.Auditing;

namespace Rawaq.Application.Features.Identity.Audit.Common;

/// <summary>The audit filters. <c>From</c>/<c>To</c> are Kuwait calendar days, both inclusive.</summary>
public sealed record AuditFilter(
    Guid? ActorId, string? Action, string? Category, string? Entity, Guid? EntityId, DateOnly? From, DateOnly? To, string? Q)
{
    public static bool IsValidCategory(string? category) =>
        string.IsNullOrEmpty(category) || category is AuditLogEntry.SecurityCategory or AuditLogEntry.DataCategory;
}
