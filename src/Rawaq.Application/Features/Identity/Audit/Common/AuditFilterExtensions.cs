// The calls below are translated to SQL (lower(x) / strpos), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311, CA1862
using Rawaq.Application.Common.Time;
using Rawaq.Domain.Auditing;

namespace Rawaq.Application.Features.Identity.Audit.Common;

internal static class AuditFilterExtensions
{
    public static IQueryable<AuditLogEntry> Apply(this IQueryable<AuditLogEntry> entries, AuditFilter filter)
    {
        var query = entries;
        if (filter.ActorId is { } actorId)
        {
            query = query.Where(e => e.ActorId == actorId);
        }

        if (!string.IsNullOrEmpty(filter.Action))
        {
            var action = filter.Action;
            query = query.Where(e => e.Action == action);
        }

        if (!string.IsNullOrEmpty(filter.Category))
        {
            var category = filter.Category;
            query = query.Where(e => e.Category == category);
        }

        if (!string.IsNullOrEmpty(filter.Entity))
        {
            var entity = filter.Entity;
            query = query.Where(e => e.Entity == entity);
        }

        if (filter.EntityId is { } entityId)
        {
            query = query.Where(e => e.EntityId == entityId);
        }

        if (filter.From is { } from)
        {
            var start = KuwaitDays.StartOf(from);
            query = query.Where(e => e.At >= start);
        }

        if (filter.To is { } to)
        {
            var end = KuwaitDays.EndOf(to);
            query = query.Where(e => e.At < end);
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var q = filter.Q.Trim().ToLowerInvariant();
            query = query.Where(e => (e.Target != null && e.Target.ToLower().Contains(q)) || (e.Details != null && e.Details.ToLower().Contains(q)));
        }

        return query;
    }
}
