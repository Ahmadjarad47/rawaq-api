namespace Rawaq.Domain.Ops;

/// <summary>
/// One row of <c>ops.backup_runs</c>: a backup, an off-site copy or a restore test. Written by the shell scripts of the backup container
/// (<c>psql</c>), never by the API, which only reads it (spec 26 section 2.4), so there is no way to create one here.
/// </summary>
public sealed class BackupRun
{
    private BackupRun()
    {
    }

    public long Id { get; private set; }

    /// <summary>One of <see cref="BackupRunKinds"/>.</summary>
    public string Kind { get; private set; } = string.Empty;

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    public bool Ok { get; private set; }

    public string? File { get; private set; }

    public long? SizeBytes { get; private set; }

    public string? Sha256 { get; private set; }

    /// <summary>The reason of a failure (the first 1000 characters).</summary>
    public string? Message { get; private set; }

    /// <summary>When the run ended (or began, for a row without an end).</summary>
    public DateTimeOffset At => FinishedAt ?? StartedAt;
}
