namespace Rawaq.Application.Abstractions.Ops;

/// <summary>
/// Where the backup watch (spec 26 section 2.8) reports a failed run or a stale backup. The implementation writes an <c>Error</c> to the log (Seq and Sentry pick it up) and, through the in-app
/// notifier of part 18, a notification for everyone who holds <c>setup.edit</c> (deduped on <see cref="BackupAlert.DedupeKey"/>).
/// </summary>
public interface IBackupAlerts
{
    Task RaiseAsync(BackupAlert alert, CancellationToken cancellationToken);
}
