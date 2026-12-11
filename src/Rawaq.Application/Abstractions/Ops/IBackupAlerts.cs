namespace Rawaq.Application.Abstractions.Ops;

/// <summary>
/// Where the backup watch (spec 26 section 2.8) reports a failed run or a stale backup. Today it only writes an <c>Error</c> to the log
/// (Seq and Sentry pick it up) because the in-app notifier of part 18 does not exist yet.
/// TODO(part 18): when <c>INotifier</c> lands, add an implementation that calls
/// <c>Notify(permission: "setup.edit", kind: alert.Kind, dedupeKey: alert.DedupeKey, ...)</c> and register it instead of the logging one.
/// </summary>
public interface IBackupAlerts
{
    Task RaiseAsync(BackupAlert alert, CancellationToken cancellationToken);
}
