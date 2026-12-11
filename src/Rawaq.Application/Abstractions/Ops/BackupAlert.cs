namespace Rawaq.Application.Abstractions.Ops;

/// <summary>
/// <c>Kind</c> is <c>ops.backup-failed</c> or <c>ops.backup-stale</c>; <c>DedupeKey</c> is <c>backup-run:{id}</c> for a failed run (once per failure)
/// and <c>backup-stale:{day}</c> for a stale backup.
/// </summary>
public sealed record BackupAlert(string Kind, string DedupeKey, string Message);
