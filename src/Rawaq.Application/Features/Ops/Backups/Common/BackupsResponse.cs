namespace Rawaq.Application.Features.Ops.Backups.Common;

/// <summary>
/// Spec 26 section 2.9. <c>Status</c>: <c>ok</c>, <c>stale</c> (no good backup lately, or the restore test is late; also when nothing was ever
/// recorded) or <c>failing</c> (the latest backup, off-site copy or restore test failed).
/// </summary>
public sealed record BackupsResponse(
    BackupRunSummary? LastBackup,
    BackupRunSummary? LastOffsite,
    BackupRunSummary? LastRestoreTest,
    string Status,
    IReadOnlyList<BackupRunResponse> Runs);
