using System.Globalization;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Ops;

/// <summary>Helpers of the part 26 tests: rows of <c>ops.backup_runs</c> the way the backup scripts write them.</summary>
internal static class BackupsApi
{
    public const string Base = "/api/v1/ops/backups";

    public static Task ClearAsync(ApiFactory factory) => factory.ExecuteAsync("TRUNCATE ops.backup_runs RESTART IDENTITY;");

    /// <summary>One run that started <paramref name="hoursAgo"/> hours ago and took a minute.</summary>
    public static Task AddAsync(ApiFactory factory, string kind, double hoursAgo, bool ok = true, string? file = null, long? size = null, string? message = null)
    {
        var started = DateTimeOffset.UtcNow.AddHours(-hoursAgo);
        var finished = started.AddMinutes(1);
        return factory.ExecuteAsync(string.Create(CultureInfo.InvariantCulture, $"""
            INSERT INTO ops.backup_runs (kind, started_at, finished_at, ok, file, size_bytes, message)
            VALUES ('{kind}', '{started:O}', '{finished:O}', {(ok ? "true" : "false")},
                    {(file is null ? "NULL" : $"'{file}'")}, {(size is null ? "NULL" : size.Value.ToString(CultureInfo.InvariantCulture))}, {(message is null ? "NULL" : $"'{message}'")});
            """));
    }
}
