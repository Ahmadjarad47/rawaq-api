using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Common;

namespace Rawaq.Infrastructure.Persistence;

/// <summary>One tracked entity change translated through the ChangeMap.</summary>
public sealed record EntityChange(string Topic, Guid Id, string Action, IReadOnlyList<string> Tags, object Entity);

public static class ChangeCollector
{
    /// <summary>Reads the change tracker (before the save) and returns one change per mapped entity.</summary>
    public static List<EntityChange> Collect(DbContext context, ChangeMapRegistry registry)
    {
        var changes = new List<EntityChange>();
        foreach (var entry in context.ChangeTracker.Entries())
        {
            var action = entry.State switch
            {
                EntityState.Added => ChangeActions.Created,
                EntityState.Modified => ChangeActions.Updated,
                EntityState.Deleted => ChangeActions.Deleted,
                _ => null,
            };

            if (action is null || registry.Find(entry.Entity.GetType()) is not { } rule)
            {
                continue;
            }

            var id = rule.IdOf(entry.Entity);
            var tags = new List<string> { rule.Topic, $"{rule.Topic}:{id}" };
            tags.AddRange(rule.ExtraTags(entry.Entity));
            changes.Add(new EntityChange(rule.Topic, id, action, tags, entry.Entity));
        }

        return changes;
    }

    /// <summary>One event per (topic, id): deleted wins over created wins over updated; the highest version is kept.</summary>
    public static IEnumerable<(string Topic, Guid Id, string Action, uint Version)> Collapse(IEnumerable<EntityChange> changes) =>
        changes.GroupBy(c => (c.Topic, c.Id)).Select(g =>
        {
            var action = g.Any(c => c.Action == ChangeActions.Deleted) ? ChangeActions.Deleted
                : g.Any(c => c.Action == ChangeActions.Created) ? ChangeActions.Created
                : ChangeActions.Updated;
            var version = g.Max(c => c.Entity is Entity e ? e.Version : 0u);
            return (g.Key.Topic, g.Key.Id, action, version);
        });
}
