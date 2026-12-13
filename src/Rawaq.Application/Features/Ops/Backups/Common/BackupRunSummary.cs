namespace Rawaq.Application.Features.Ops.Backups.Common;

/// <summary>The short form of the last run of a kind (spec 26 section 2.9): <c>At</c> is when it ended.</summary>
public sealed record BackupRunSummary(DateTimeOffset At, bool Ok, long? SizeBytes, string? File);
