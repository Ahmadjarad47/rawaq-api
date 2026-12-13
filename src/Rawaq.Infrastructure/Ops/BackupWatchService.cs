using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Ops;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Ops.Backups.Common;
using Rawaq.Infrastructure.Outbox;

namespace Rawaq.Infrastructure.Ops;

/// <summary>
/// Spec 26 section 2.8: every hour reads <c>ops.backup_runs</c> and raises one alert for each failed run it has not reported yet
/// (<c>backup-run:{id}</c>) and one when the backups went stale (once per episode). Runs on the instances where the background
/// processors are enabled, like the other jobs. The alert goes through <see cref="IBackupAlerts"/>.
/// </summary>
public sealed partial class BackupWatchService(
    IServiceScopeFactory scopes,
    IClock clock,
    BackupThresholds thresholds,
    IBackupAlerts alerts,
    IOptions<EventsOptions> options,
    ILogger<BackupWatchService> logger) : BackgroundService
{
    /// <summary>Failures older than this are history, not news (a restart does not re-report last month's failure).</summary>
    private static readonly TimeSpan Lookback = TimeSpan.FromHours(48);

    private readonly HashSet<long> _reported = [];
    private bool _staleReported;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ProcessorEnabled)
        {
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RunOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogFailed(logger, ex);
                }

                await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down
        }
    }

    /// <summary>One pass. Returns the number of alerts raised.</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var now = clock.UtcNow;
        var raised = 0;

        var since = now - Lookback;
        var failed = await db.BackupRuns.AsNoTracking()
            .Where(r => !r.Ok && r.StartedAt >= since)
            .OrderBy(r => r.Id)
            .ToListAsync(cancellationToken);
        foreach (var run in failed.Where(r => !_reported.Contains(r.Id)))
        {
            var file = string.IsNullOrEmpty(run.File) ? string.Empty : $" ({run.File})";
            await alerts.RaiseAsync(
                new BackupAlert("ops.backup-failed", $"backup-run:{run.Id}", $"The {run.Kind} run failed{file}: {run.Message}"),
                cancellationToken);
            _reported.Add(run.Id);
            raised++;
        }

        var snapshot = await BackupSnapshot.LoadAsync(db, cancellationToken);
        var health = snapshot.Evaluate(now, thresholds);
        if (health == BackupHealth.Stale && !_staleReported)
        {
            var last = snapshot.LastOkBackup is null ? "never" : snapshot.LastOkBackup.At.ToString("u", CultureInfo.InvariantCulture);
            await alerts.RaiseAsync(
                new BackupAlert("ops.backup-stale", $"backup-stale:{now:yyyy-MM-dd}", $"No successful backup in the last {thresholds.BackupStale.TotalHours:0} hours (last good one: {last}), or the restore test is late."),
                cancellationToken);
            _staleReported = true;
            raised++;
        }
        else if (health != BackupHealth.Stale)
        {
            _staleReported = false;
        }

        return raised;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The backup watch failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
