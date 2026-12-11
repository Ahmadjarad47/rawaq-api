namespace Rawaq.Application.Features.Ops.Backups.Common;

/// <summary>The verdict on the backups. <see cref="None"/> means no run was ever recorded (a stack without the backup container).</summary>
public enum BackupHealth
{
    Ok,
    Stale,
    Failing,
    None,
}
