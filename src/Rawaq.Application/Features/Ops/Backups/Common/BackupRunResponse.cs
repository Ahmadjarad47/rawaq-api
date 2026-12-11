namespace Rawaq.Application.Features.Ops.Backups.Common;

/// <summary>One line of <c>ops.backup_runs</c> (<c>Kind</c>: backup, offsite or restore_test).</summary>
public sealed record BackupRunResponse(long Id, string Kind, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, bool Ok, string? File, long? SizeBytes, string? Sha256, string? Message);
