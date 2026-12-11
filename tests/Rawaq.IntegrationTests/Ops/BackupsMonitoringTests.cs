using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Rawaq.Application.Abstractions.Ops;
using Rawaq.Infrastructure.Ops;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Ops;

/// <summary>S26.10 to S26.14 (spec 26 section 5). S26.1 to S26.9 are the shell scenarios of <c>ops/backup/test/run-all.sh</c>.</summary>
[Collection(ApiCollection.Name)]
public sealed class BackupsMonitoringTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => BackupsApi.ClearAsync(factory);

    public Task DisposeAsync() => BackupsApi.ClearAsync(factory);

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static string CheckStatus(JsonElement body, string name) =>
        body.GetProperty("checks").EnumerateArray().Single(c => c.GetProperty("name").GetString() == name).GetProperty("status").GetString()!;

    [Fact]
    public async Task S26_10_ready_is_200_with_postgres_and_redis_up_and_503_when_redis_is_down()
    {
        using var client = factory.CreateClient();
        var ready = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        var checks = (await ReadAsync(ready)).GetProperty("checks").EnumerateArray().Select(c => c.GetProperty("name").GetString()).ToList();
        Assert.Equivalent(new[] { "postgresql", "redis", "outbox" }, checks);

        await using var host = factory.CreateHost(configure: builder =>
            builder.UseSetting("ConnectionStrings:Cache", "localhost:1,abortConnect=false,connectTimeout=500,syncTimeout=500"));
        using var broken = host.CreateClient();
        var down = await broken.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, down.StatusCode);
        Assert.Equal("Unhealthy", (await ReadAsync(down)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, (await broken.GetAsync("/health/live")).StatusCode);
    }

    [Fact]
    public async Task S26_11_a_30_hour_old_backup_makes_health_degraded_but_ready_stays_200()
    {
        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 30, file: "rawaq-old.dump", size: 1000);
        using var client = factory.CreateClient();

        var health = await client.GetAsync("/health");
        var ready = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        var body = await ReadAsync(health);
        Assert.Equal("Degraded", CheckStatus(body, "backup"));
        Assert.Equal("Degraded", body.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.DoesNotContain(
            (await ReadAsync(ready)).GetProperty("checks").EnumerateArray(),
            c => c.GetProperty("name").GetString() == "backup");
    }

    [Fact]
    public async Task S26_11_a_recent_backup_and_a_passing_restore_test_keep_health_healthy()
    {
        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 2, file: "rawaq-new.dump", size: 2000);
        await BackupsApi.AddAsync(factory, "restore_test", hoursAgo: 24, file: "rawaq-new.dump");
        using var client = factory.CreateClient();

        var body = await ReadAsync(await client.GetAsync("/health"));

        Assert.Equal("Healthy", CheckStatus(body, "backup"));
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task S26_11_a_failed_restore_test_and_a_restore_test_older_than_8_days_are_degraded()
    {
        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 2, file: "rawaq-new.dump");
        await BackupsApi.AddAsync(factory, "restore_test", hoursAgo: 24 * 9, file: "rawaq-old.dump");
        using var client = factory.CreateClient();

        Assert.Equal("Degraded", CheckStatus(await ReadAsync(await client.GetAsync("/health")), "backup"));

        await BackupsApi.AddAsync(factory, "restore_test", hoursAgo: 1, ok: false, message: "boom");

        Assert.Equal("Degraded", CheckStatus(await ReadAsync(await client.GetAsync("/health")), "backup"));
    }

    [Fact]
    public async Task S26_12_the_endpoint_needs_setup_view()
    {
        var id = Guid.CreateVersion7();
        using var client = factory.ClientFor(id);

        var response = await client.GetAsync(BackupsApi.Base);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(BackupsApi.Base)).StatusCode);
    }

    [Fact]
    public async Task S26_12_status_is_ok_stale_or_failing_with_the_last_results()
    {
        var id = Guid.CreateVersion7();
        factory.Permissions.Grant(id, "setup.view");
        using var client = factory.ClientFor(id);

        // Nothing recorded yet: stale, no last results.
        var empty = await ReadAsync(await client.GetAsync(BackupsApi.Base));
        Assert.Equal("stale", empty.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("lastBackup").ValueKind);
        Assert.Equal(0, empty.GetProperty("runs").GetArrayLength());

        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 1, file: "rawaq-20261210-0300.dump", size: 4096);
        await BackupsApi.AddAsync(factory, "restore_test", hoursAgo: 20, file: "rawaq-20261210-0300.dump");
        var ok = await ReadAsync(await client.GetAsync(BackupsApi.Base));
        Assert.Equal("ok", ok.GetProperty("status").GetString());
        Assert.True(ok.GetProperty("lastBackup").GetProperty("ok").GetBoolean());
        Assert.Equal(4096, ok.GetProperty("lastBackup").GetProperty("sizeBytes").GetInt64());
        Assert.Equal("rawaq-20261210-0300.dump", ok.GetProperty("lastBackup").GetProperty("file").GetString());
        Assert.Equal(JsonValueKind.Null, ok.GetProperty("lastOffsite").ValueKind);
        Assert.Equal(JsonValueKind.Object, ok.GetProperty("lastRestoreTest").ValueKind);
        Assert.Equal(2, ok.GetProperty("runs").GetArrayLength());
        Assert.Equal("backup", ok.GetProperty("runs")[0].GetProperty("kind").GetString());

        await BackupsApi.ClearAsync(factory);
        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 30, file: "rawaq-old.dump");
        Assert.Equal("stale", (await ReadAsync(await client.GetAsync(BackupsApi.Base))).GetProperty("status").GetString());

        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 1, ok: false, message: "pg_dump failed");
        var failing = await ReadAsync(await client.GetAsync(BackupsApi.Base + "?take=1"));
        Assert.Equal("failing", failing.GetProperty("status").GetString());
        Assert.False(failing.GetProperty("lastBackup").GetProperty("ok").GetBoolean());
        Assert.Equal(1, failing.GetProperty("runs").GetArrayLength());
        Assert.Equal("pg_dump failed", failing.GetProperty("runs")[0].GetProperty("message").GetString());
    }

    [Fact]
    public async Task S26_12_a_failed_off_site_copy_is_failing()
    {
        var id = Guid.CreateVersion7();
        factory.Permissions.Grant(id, "setup.view");
        using var client = factory.ClientFor(id);
        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 1, file: "rawaq-new.dump");
        await BackupsApi.AddAsync(factory, "offsite", hoursAgo: 1, ok: false, message: "refused: BACKUP_ENCRYPTION_PASSPHRASE is empty");

        var body = await ReadAsync(await client.GetAsync(BackupsApi.Base));

        Assert.Equal("failing", body.GetProperty("status").GetString());
        Assert.False(body.GetProperty("lastOffsite").GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task S26_13_the_watch_service_raises_one_alert_per_failed_run_even_when_it_runs_twice()
    {
        var alerts = new RecordingAlerts();
        await using var host = factory.CreateHost(configure: builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IBackupAlerts>();
                services.AddSingleton<IBackupAlerts>(alerts);
            }));
        _ = host.CreateClient();
        var watch = host.Services.GetRequiredService<BackupWatchService>();
        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 0.5, ok: false, message: "pg_dump failed");

        await watch.RunOnceAsync(CancellationToken.None);
        await watch.RunOnceAsync(CancellationToken.None);

        var alert = Assert.Single(alerts.Raised);
        Assert.Equal("ops.backup-failed", alert.Kind);
        Assert.Matches(@"^backup-run:\d+$", alert.DedupeKey);
        Assert.Contains("pg_dump failed", alert.Message, StringComparison.Ordinal);

        // A second failure is a new alert; a good backup that is too old raises the stale alert once.
        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 0.2, ok: false, message: "again");
        await watch.RunOnceAsync(CancellationToken.None);
        Assert.Equal(2, alerts.Raised.Count);
    }

    [Fact]
    public async Task S26_13_the_watch_service_raises_the_stale_alert_once_per_episode()
    {
        var alerts = new RecordingAlerts();
        await using var host = factory.CreateHost(configure: builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IBackupAlerts>();
                services.AddSingleton<IBackupAlerts>(alerts);
            }));
        _ = host.CreateClient();
        var watch = host.Services.GetRequiredService<BackupWatchService>();
        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 30);

        await watch.RunOnceAsync(CancellationToken.None);
        await watch.RunOnceAsync(CancellationToken.None);

        var alert = Assert.Single(alerts.Raised);
        Assert.Equal("ops.backup-stale", alert.Kind);

        // Recovered, then stale again: a new episode, a new alert.
        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 0.1);
        await watch.RunOnceAsync(CancellationToken.None);
        await BackupsApi.ClearAsync(factory);
        await BackupsApi.AddAsync(factory, "backup", hoursAgo: 40);
        await watch.RunOnceAsync(CancellationToken.None);
        Assert.Equal(2, alerts.Raised.Count);
    }

    [Fact]
    public async Task S26_13_without_a_notifier_the_default_alert_sink_is_the_log()
    {
        Assert.IsType<LoggingBackupAlerts>(factory.Services.GetRequiredService<IBackupAlerts>());
        await factory.Services.GetRequiredService<IBackupAlerts>().RaiseAsync(new BackupAlert("ops.backup-failed", "backup-run:1", "x"), CancellationToken.None);
    }

    [Fact]
    public async Task S26_14_without_a_dsn_sentry_is_not_started()
    {
        Assert.Null(factory.Services.GetService<Sentry.IHub>());
        using var client = factory.ClientFor(Guid.CreateVersion7());

        var response = await client.GetAsync("/api/v1/probe/boom");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    [Fact]
    public async Task S26_14_with_a_dsn_a_500_reaches_sentry_without_the_authorization_header_or_the_request_body()
    {
        var transport = new CapturingTransport();
        await using var host = factory.CreateHost(configure: builder =>
        {
            builder.UseSetting("Sentry:Dsn", "http://publickey@localhost:9/1");
            builder.ConfigureTestServices(services =>
                services.PostConfigure<Sentry.AspNetCore.SentryAspNetCoreOptions>(options => options.Transport = transport));
        });
        var id = Guid.CreateVersion7();
        using var client = factory.ClientFor(id, host);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/probe/boom");
        request.Headers.Add("Cookie", "session=top-secret-cookie");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await host.Services.GetRequiredService<Sentry.IHub>().FlushAsync(TimeSpan.FromSeconds(10));

        var payload = transport.Payloads;
        Assert.NotEmpty(payload);
        var all = string.Join('\n', payload);
        Assert.Contains("secret internal detail", all, StringComparison.Ordinal);
        Assert.Contains("\"request\"", all, StringComparison.Ordinal);
        Assert.DoesNotContain("top-secret-cookie", all, StringComparison.Ordinal);
        Assert.DoesNotContain("Bearer ", all, StringComparison.Ordinal);
        Assert.DoesNotContain("\"Authorization\":\"", all, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"Cookie\":\"", all, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class RecordingAlerts : IBackupAlerts
    {
        public List<BackupAlert> Raised { get; } = [];

        public Task RaiseAsync(BackupAlert alert, CancellationToken cancellationToken)
        {
            Raised.Add(alert);
            return Task.CompletedTask;
        }
    }

    private sealed class CapturingTransport : Sentry.Extensibility.ITransport
    {
        private readonly List<string> _payloads = [];

        public IReadOnlyList<string> Payloads
        {
            get
            {
                lock (_payloads)
                {
                    return [.. _payloads];
                }
            }
        }

        public async Task SendEnvelopeAsync(Sentry.Protocol.Envelopes.Envelope envelope, CancellationToken cancellationToken = default)
        {
            using var stream = new MemoryStream();
            await envelope.SerializeAsync(stream, null, cancellationToken);
            lock (_payloads)
            {
                _payloads.Add(System.Text.Encoding.UTF8.GetString(stream.ToArray()));
            }
        }
    }
}
