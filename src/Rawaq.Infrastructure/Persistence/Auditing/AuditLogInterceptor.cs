using Rawaq.Domain.Auditing;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;

namespace Rawaq.Infrastructure.Persistence.Auditing;

/// <summary>
/// Adds a <c>data</c> <see cref="AuditLogEntry"/> for every inserted, updated or deleted <see cref="IAuditable"/> record,
/// inside the same save (same transaction). Insert and delete store every column, update only the changed ones.
/// Columns marked <c>ExcludeFromAudit</c> and the concurrency token are never stored. Must run after the stamping interceptor.
/// </summary>
public sealed class AuditLogInterceptor(IUserContext user, IClock clock) : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private List<AuditLogEntry> _added = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context)
        {
            Write(context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        _added = [];
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        // A retried save would otherwise add the same audit rows twice.
        foreach (var entry in _added)
        {
            eventData.Context?.Entry(entry).State = EntityState.Detached;
        }

        _added = [];
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void Write(DbContext context)
    {
        var entries = context.ChangeTracker.Entries<IAuditable>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(Describe)
            .OfType<AuditLogEntry>()
            .ToList();

        _added = entries;
        context.Set<AuditLogEntry>().AddRange(entries);
    }

    private AuditLogEntry? Describe(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey()?.Properties;
        if (key is not [var keyProperty] || entry.Property(keyProperty.Name).CurrentValue is not Guid entityId)
        {
            return null;
        }

        var properties = entry.Properties
            .Where(p => !p.Metadata.IsExcludedFromAudit() && !p.Metadata.IsConcurrencyToken)
            .ToList();

        var (verb, before, after) = entry.State switch
        {
            EntityState.Added => ("insert", null, Snapshot(properties, p => p.CurrentValue)),
            EntityState.Deleted => ("delete", Snapshot(properties, p => p.OriginalValue), null),
            _ => Changed(properties),
        };

        // An update that only touched excluded columns leaves nothing to record.
        if (verb == "update" && after is null)
        {
            return null;
        }

        var table = entry.Metadata.GetTableName();
        var schema = entry.Metadata.GetSchema();

        return new AuditLogEntry
        {
            At = clock.UtcNow,
            Category = AuditLogEntry.DataCategory,
            Action = $"{JsonNamingPolicy.KebabCaseLower.ConvertName(entry.Metadata.ClrType.Name)}.{verb}",
            ActorId = user.UserId,
            ActorName = user.UserName,
            Entity = schema is null ? table : $"{schema}.{table}",
            EntityId = entityId,
            Before = before,
            After = after,
            Ip = IPAddress.TryParse(user.IpAddress, out var ip) ? ip : null,
            TraceId = Activity.Current?.TraceId.ToString(),
        };
    }

    private static (string, string?, string?) Changed(List<PropertyEntry> properties)
    {
        var modified = properties.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue)).ToList();
        return modified.Count == 0
            ? ("update", null, null)
            : ("update", Snapshot(modified, p => p.OriginalValue), Snapshot(modified, p => p.CurrentValue));
    }

    private static string Snapshot(IEnumerable<PropertyEntry> properties, Func<PropertyEntry, object?> value) =>
        JsonSerializer.Serialize(
            properties.ToDictionary(p => JsonNamingPolicy.CamelCase.ConvertName(p.Metadata.Name), value),
            Json);
}
