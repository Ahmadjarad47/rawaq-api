namespace Rawaq.Domain.Ops;

/// <summary>The values of <c>ops.backup_runs.kind</c> (spec 26 section 2.4).</summary>
public static class BackupRunKinds
{
    public const string Backup = "backup";

    public const string Offsite = "offsite";

    public const string RestoreTest = "restore_test";
}
