using Microsoft.Extensions.Diagnostics.HealthChecks;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Ops.Backups.Common;

namespace Rawaq.Infrastructure.Ops;

/// <summary>
/// <c>backup</c> in <c>GET /health</c> (tag <c>ops</c>, deliberately not <c>ready</c>: a late backup must not stop the API or make Docker restart it, R11).
/// Degraded when the latest run failed, the last good backup is older than <c>Ops:BackupStaleHours</c> or the restore test is older than
/// <c>Ops:RestoreTestStaleDays</c>. Healthy when no run was ever recorded (a stack without the backup container, e.g. development).
/// </summary>
public sealed class BackupHealthCheck(IApplicationDbContext db, IClock clock, BackupThresholds thresholds) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var snapshot = await BackupSnapshot.LoadAsync(db, cancellationToken);
            return snapshot.Evaluate(clock.UtcNow, thresholds) switch
            {
                BackupHealth.Ok => HealthCheckResult.Healthy("The last backup is recent and the restore test passes."),
                BackupHealth.None => HealthCheckResult.Healthy("No backup run was recorded yet."),
                BackupHealth.Failing => HealthCheckResult.Degraded("The latest backup, off-site copy or restore test failed."),
                _ => HealthCheckResult.Degraded("No successful backup lately, or the restore test is late."),
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return HealthCheckResult.Degraded("The backup runs could not be read.", ex);
        }
    }
}
