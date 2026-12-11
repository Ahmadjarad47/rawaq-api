namespace Rawaq.Application.Features.Ops.Backups.Common;

/// <summary>When a backup or a restore test counts as late (spec 26 section 3: <c>Ops__BackupStaleHours</c> 26, <c>Ops__RestoreTestStaleDays</c> 8).</summary>
public sealed record BackupThresholds(TimeSpan BackupStale, TimeSpan RestoreTestStale)
{
    public const string Section = "Ops";

    public static BackupThresholds Default { get; } = new(TimeSpan.FromHours(26), TimeSpan.FromDays(8));
}
