using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Ops;

namespace Rawaq.Application.Features.Ops.Backups.Common;

/// <summary>
/// The latest run of each kind and the latest successful backup, read with four small index lookups on <c>(kind, started_at DESC)</c>.
/// Spec 26 section 2.5 and 2.9: the same rule feeds the <c>backup</c> health check, the admin endpoint and the watch service.
/// </summary>
public sealed record BackupSnapshot(BackupRun? LastBackup, BackupRun? LastOkBackup, BackupRun? LastOffsite, BackupRun? LastRestoreTest)
{
    public static async Task<BackupSnapshot> LoadAsync(IApplicationDbContext db, CancellationToken cancellationToken)
    {
        var runs = db.BackupRuns.AsNoTracking();
        var lastBackup = await runs.Where(r => r.Kind == BackupRunKinds.Backup).OrderByDescending(r => r.StartedAt).FirstOrDefaultAsync(cancellationToken);
        var lastOkBackup = lastBackup is { Ok: true }
            ? lastBackup
            : await runs.Where(r => r.Kind == BackupRunKinds.Backup && r.Ok).OrderByDescending(r => r.StartedAt).FirstOrDefaultAsync(cancellationToken);
        var lastOffsite = await runs.Where(r => r.Kind == BackupRunKinds.Offsite).OrderByDescending(r => r.StartedAt).FirstOrDefaultAsync(cancellationToken);
        var lastRestoreTest = await runs.Where(r => r.Kind == BackupRunKinds.RestoreTest).OrderByDescending(r => r.StartedAt).FirstOrDefaultAsync(cancellationToken);
        return new BackupSnapshot(lastBackup, lastOkBackup, lastOffsite, lastRestoreTest);
    }

    /// <summary>
    /// <c>Failing</c>: the latest backup, off-site copy or restore test failed. <c>Stale</c>: no successful backup in the last
    /// <see cref="BackupThresholds.BackupStale"/> or the latest restore test is older than <see cref="BackupThresholds.RestoreTestStale"/>.
    /// A restore test that never ran is not stale: a new install has until its first Saturday.
    /// </summary>
    public BackupHealth Evaluate(DateTimeOffset now, BackupThresholds thresholds)
    {
        if (LastBackup is null && LastOffsite is null && LastRestoreTest is null)
        {
            return BackupHealth.None;
        }

        if (LastBackup is { Ok: false } || LastOffsite is { Ok: false } || LastRestoreTest is { Ok: false })
        {
            return BackupHealth.Failing;
        }

        if (LastOkBackup is null || now - LastOkBackup.At > thresholds.BackupStale)
        {
            return BackupHealth.Stale;
        }

        return LastRestoreTest is not null && now - LastRestoreTest.At > thresholds.RestoreTestStale ? BackupHealth.Stale : BackupHealth.Ok;
    }
}
