using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rawaq.Application.Abstractions.Ops;
using Rawaq.Infrastructure.Ops;
using Rawaq.IntegrationTests.Identity;
using Rawaq.IntegrationTests.Infrastructure;
using Rawaq.IntegrationTests.Messaging;

namespace Rawaq.IntegrationTests.Ops;

/// <summary>S26.13 finished by part 23: the backup alerts reach the staff through <c>INotifier</c> (setup.edit, deduped) and still write the log line.</summary>
[Collection(ApiCollection.Name)]
public sealed class BackupAlertNotificationTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetMessagingAsync();

    public Task DisposeAsync() => factory.ResetMessagingAsync();

    private sealed class RecordingLogger : ILogger<NotifyingBackupAlerts>
    {
        public List<(LogLevel Level, string Text)> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add((logLevel, formatter(state, exception)));
    }

    [Fact]
    public async Task S26_13_the_default_alert_sink_is_the_notifying_one()
    {
        Assert.IsType<NotifyingBackupAlerts>(factory.Services.GetRequiredService<IBackupAlerts>());
        await Task.CompletedTask;
    }

    [Fact]
    public async Task S26_13_a_failed_backup_makes_one_notification_for_setup_edit_even_when_raised_twice_and_the_log_line_is_kept()
    {
        var logger = new RecordingLogger();
        var alerts = new NotifyingBackupAlerts(factory.Services.GetRequiredService<IServiceScopeFactory>(), logger);
        var alert = new BackupAlert("ops.backup-failed", "backup-run:42", "The backup run failed (rawaq.dump): pg_dump exited with 1");

        await alerts.RaiseAsync(alert, CancellationToken.None);
        await alerts.RaiseAsync(alert, CancellationToken.None);

        Assert.Equal(1, await factory.CountAsync("SELECT count(*) FROM messaging.notifications WHERE dedupe_key = 'backup-run:42'"));
        Assert.Equal("ops-backup-failed", await factory.ScalarAsync("SELECT kind FROM messaging.notifications WHERE dedupe_key = 'backup-run:42'"));
        Assert.Equal("setup.edit", await factory.ScalarAsync("SELECT audience_permission FROM messaging.notifications WHERE dedupe_key = 'backup-run:42'"));
        Assert.Equal("bad", await factory.ScalarAsync("SELECT severity FROM messaging.notifications WHERE dedupe_key = 'backup-run:42'"));
        Assert.Contains("pg_dump exited with 1", await factory.ScalarAsync("SELECT body_ar FROM messaging.notifications WHERE dedupe_key = 'backup-run:42'"), StringComparison.Ordinal);
        Assert.Equal(2, logger.Lines.Count(l => l.Level == LogLevel.Error && l.Text.Contains("backup-run:42", StringComparison.Ordinal)));

        using var owner = await factory.SignedInClientAsync(IdentityApi.OwnerEmail);
        var seen = await MessagingApi.ListAsync(owner);
        Assert.Equal(1, seen.GetProperty("total").GetInt32());
        var viewer = Guid.CreateVersion7();
        factory.Permissions.Grant(viewer, "setup.view");
        using var viewerClient = factory.ClientFor(viewer);
        Assert.Equal(0, (await MessagingApi.ListAsync(viewerClient)).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task S26_13_the_stale_alert_is_its_own_notification()
    {
        var alerts = new NotifyingBackupAlerts(factory.Services.GetRequiredService<IServiceScopeFactory>(), new RecordingLogger());

        await alerts.RaiseAsync(new BackupAlert("ops.backup-stale", "backup-stale:2026-12-11", "No successful backup in the last 26 hours"), CancellationToken.None);
        await alerts.RaiseAsync(new BackupAlert("ops.backup-failed", "backup-run:7", "failed"), CancellationToken.None);

        Assert.Equal(2, await factory.CountAsync("SELECT count(*) FROM messaging.notifications"));
        Assert.Equal("ops-backup-stale", await factory.ScalarAsync("SELECT kind FROM messaging.notifications WHERE dedupe_key = 'backup-stale:2026-12-11'"));
    }
}
