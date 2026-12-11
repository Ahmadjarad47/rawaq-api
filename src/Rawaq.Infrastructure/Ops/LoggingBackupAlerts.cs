using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Ops;

namespace Rawaq.Infrastructure.Ops;

/// <summary>
/// The only <see cref="IBackupAlerts"/> until part 18: an <c>Error</c> log line (it reaches Seq, the Warning+ log file and Sentry when enabled).
/// TODO(part 18): replace by an implementation over <c>INotifier</c> (see <see cref="IBackupAlerts"/>).
/// </summary>
public sealed partial class LoggingBackupAlerts(ILogger<LoggingBackupAlerts> logger) : IBackupAlerts
{
    public Task RaiseAsync(BackupAlert alert, CancellationToken cancellationToken)
    {
        LogAlert(logger, alert.Kind, alert.DedupeKey, alert.Message);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Backup alert {Kind} ({DedupeKey}): {Message}")]
    private static partial void LogAlert(ILogger logger, string kind, string dedupeKey, string message);
}
