using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Ops;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;
using Rawaq.Infrastructure.Persistence;

namespace Rawaq.Infrastructure.Ops;

/// <summary>
/// The <see cref="IBackupAlerts"/> of the system (spec 26 section 2.8, finished by part 23): an <c>Error</c> log line (it reaches Seq, the Warning+ log file and Sentry when enabled) and an in-app notification for
/// everyone who holds <c>setup.edit</c>, added through <see cref="INotifier"/> in its own transaction. The notification is idempotent on the alert's dedupe key, so a repeated alert adds nothing.
/// The notification kind is the alert kind with its dot turned into a dash (<c>ops.backup-failed</c> gives <c>ops-backup-failed</c>), because a kind is a lower-case slug.
/// </summary>
public sealed partial class NotifyingBackupAlerts(IServiceScopeFactory scopes, ILogger<NotifyingBackupAlerts> logger) : IBackupAlerts
{
    /// <summary>Where the notification leads: the setup area, where the backup status is shown.</summary>
    public const string Link = "/admin/setup";

    public async Task RaiseAsync(BackupAlert alert, CancellationToken cancellationToken)
    {
        LogAlert(logger, alert.Kind, alert.DedupeKey, alert.Message);

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notifier = scope.ServiceProvider.GetRequiredService<INotifier>();
        var (titleAr, titleEn) = alert.Kind switch
        {
            "ops.backup-stale" => ("النسخ الاحتياطي متأخر", "Backups are overdue"),
            _ => ("فشل نسخة احتياطية", "A backup failed"),
        };
        var draft = new NotificationDraft(
            alert.Kind.Replace('.', '-'),
            NotificationSeverity.Bad,
            new LocalizedText(titleAr, titleEn),
            new LocalizedText(alert.Message, alert.Message),
            Link,
            Permissions.SetupEdit,
            null,
            DedupeKey: alert.DedupeKey);
        var result = await db.InTransactionAsync(async token =>
        {
            await notifier.NotifyAsync(draft, token);
            await db.SaveChangesAsync(token);
            return Result.Success();
        }, cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"The backup alert could not be saved: {result.Error.Code}");
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Backup alert {Kind} ({DedupeKey}): {Message}")]
    private static partial void LogAlert(ILogger logger, string kind, string dedupeKey, string message);
}
