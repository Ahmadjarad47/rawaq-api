using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Rawaq.Api.Endpoints;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Crm;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Infrastructure.Outbox;
using Rawaq.Infrastructure.Persistence;
using Rawaq.Infrastructure.Seeding;
using Rawaq.IntegrationTests.Foundation.Probe;
using Rawaq.IntegrationTests.Identity;
using StackExchange.Redis;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace Rawaq.IntegrationTests.Infrastructure;

/// <summary>
/// Starts PostgreSQL and Redis containers once per test run (same images as docker-compose.yml) and hosts the real API against them.
/// The main host does not run the outbox processor: tests publish with <see cref="DrainOutboxAsync"/> so they are deterministic;
/// the processor itself is tested on hosts created with <see cref="CreateHost"/>. Test-only probe tables, endpoints and a
/// ChangeMap stand in for a business entity until part 02+ adds real ones. Sign-in is real: <see cref="SignedInClientAsync"/>
/// logs a seeded demo user in, and <see cref="ClientFor"/> provisions a bare user and session for tests that only need "a user".
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SigningKey = "integration-tests-signing-key-0123456789-abcdef";

    /// <summary>The development demo password (Seed:DemoPassword), which satisfies the password policy.</summary>
    public const string DemoPassword = "Rawaq#Dev2026";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("rawaq_tests")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7").Build();

    public string DatabaseConnectionString => _postgres.GetConnectionString();

    public string RedisConnectionString => _redis.GetConnectionString();

    /// <summary>Grants for <see cref="ClientFor"/> users: set before the user's first client is created.</summary>
    public TestPermissions Permissions { get; } = new();

    /// <summary>A second, empty database on the same server, for migration tests.</summary>
    public string EmptyDatabaseConnectionString =>
        new NpgsqlConnectionStringBuilder(DatabaseConnectionString) { Database = "rawaq_migrations" }.ConnectionString;

    public SwitchableStreamPublisher Publisher => Services.GetRequiredService<SwitchableStreamPublisher>();

    /// <summary>Counts every SQL command the API sends (see <see cref="SqlCounter"/>).</summary>
    public SqlCounter Sql { get; } = new();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());
        await _postgres.ExecScriptAsync("CREATE DATABASE rawaq_migrations;");

        // Real migrations first (before the host exists, so no background service sees a missing table), then the probe tables.
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(DatabaseConnectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        await using (var migrator = new ApplicationDbContext(options))
        {
            await migrator.Database.MigrateAsync();
            await migrator.Database.ExecuteSqlRawAsync(ProbeSql);
        }

        await Services.SeedIdentityAsync();
        await Services.SeedMasterDataAsync();
        await Services.SeedCatalogAsync();
        await Services.SeedCrmAsync();
        await Services.SeedSalesAsync();
        await Services.SeedOrdersAsync();
        await Services.SeedInventoryAsync();
        await Services.SeedOperationsAsync();
        await Services.SeedMessagingAsync();
        await ExecuteAsync("TRUNCATE public.audit_log, outbox.messages;");
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask());
    }

    /// <summary>
    /// A client signed in as a bare user with the given id: the user, a session and (when <see cref="Permissions"/> granted any)
    /// a role with those permissions are written straight to the database, and the access token comes from the real token service.
    /// </summary>
    public HttpClient ClientFor(Guid userId, WebApplicationFactory<Program>? host = null)
    {
        var sessionId = ProvisionAsync(userId).GetAwaiter().GetResult();
        var token = Services.GetRequiredService<ITokenService>().IssueAccessToken(userId, sessionId, "Test User", DateTimeOffset.UtcNow).Token;
        var client = (host ?? this).CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>A client with no cookie handling (refresh tokens are passed by hand: the cookie is Secure, the test server is http).</summary>
    public HttpClient CreateBareClient(WebApplicationFactory<Program>? host = null) =>
        (host ?? this).CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    /// <summary>Logs the seeded user in through <c>POST /auth/login</c> and returns a client carrying the access token.</summary>
    public async Task<HttpClient> SignedInClientAsync(string email, string password = DemoPassword, WebApplicationFactory<Program>? host = null)
    {
        var client = CreateBareClient(host);
        var login = await IdentityApi.LoginAsync(client, email, password);
        login.Response.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    /// <summary>
    /// A second API instance on the same Postgres and Redis (its own memory cache). <paramref name="processorEnabled"/> switches its
    /// outbox processor on; <paramref name="configure"/> may replace services or settings.
    /// </summary>
    public WebApplicationFactory<Program> CreateHost(bool processorEnabled = false, Action<IWebHostBuilder>? configure = null) =>
        WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Events:ProcessorEnabled", processorEnabled ? "true" : "false");
            configure?.Invoke(builder);
        });

    /// <summary>Publishes every pending outbox row to the stream now (what the processor does on its own).</summary>
    public async Task DrainOutboxAsync(WebApplicationFactory<Program>? host = null)
    {
        var processor = (host ?? this).Services.GetRequiredService<OutboxBatchProcessor>();
        BatchResult result;
        do
        {
            result = await processor.ProcessBatchAsync(CancellationToken.None);
        }
        while (result.Published > 0);
    }

    /// <summary>Empties the probe, audit, outbox and numbering tables and the event stream so a test starts from a known state.</summary>
    public async Task ResetAsync()
    {
        await ExecuteAsync("TRUNCATE test.probe_items, test.probe_restricted, test.probe_orders, public.audit_log, outbox.messages, numbering.counters;");

        var redis = Services.GetRequiredService<IConnectionMultiplexer>();
        await redis.GetDatabase().KeyDeleteAsync("rawaq:events");
        Publisher.Fail = false;
    }

    /// <summary>
    /// Wipes the identity tables and seeds them again (roles, owner, the twelve demo users), clears every identity cache entry
    /// and the audit, outbox and event stream, so an identity test starts from the documented seed.
    /// </summary>
    public async Task ResetIdentityAsync()
    {
        await ExecuteAsync("TRUNCATE identity.refresh_tokens, identity.sessions, identity.user_permission_overrides, identity.users, identity.role_permissions, identity.roles CASCADE;");
        await Services.SeedIdentityAsync();
        await ExecuteAsync("TRUNCATE public.audit_log, outbox.messages;");
        await Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["users", "roles", "sessions", "perm", "perm-generation", "permissions"]);
        await Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase().KeyDeleteAsync("rawaq:events");
        Publisher.Fail = false;
    }

    /// <summary>
    /// Wipes the master data tables (and, by cascade, every table that points at them: the catalog too), seeds master data and catalog again, clears their cache
    /// entries, the audit, outbox and the event stream, so a part 02 test starts from the documented seed.
    /// </summary>
    public async Task ResetMasterDataAsync()
    {
        await ExecuteAsync("TRUNCATE masterdata.site_projects, masterdata.lookups, masterdata.settings CASCADE;");
        await Services.SeedMasterDataAsync();
        await Services.SeedCatalogAsync();
        await Services.SeedCrmAsync();
        await Services.SeedSalesAsync();
        await Services.SeedOrdersAsync();
        await ReseedInventoryAsync();
        await Services.SeedOperationsAsync();
        await ExecuteAsync("TRUNCATE public.audit_log, outbox.messages;");
        await Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["lookups", "settings", "site-projects", "master-data", "eta", "products", "public-catalog", "cost-profiles", "profit", "boms", "stock", "reports", "customers", "contacts", "activities", "orders", "jobs", "inspections"]);
        await Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase().KeyDeleteAsync("rawaq:events");
        Publisher.Fail = false;
    }

    /// <summary>
    /// Empties the messaging tables (notifications and their reads, outbound messages, job runs), puts the messaging settings back to the defaults, seeds the missing templates again at their starting texts,
    /// clears the caches, the outbox and the event stream, so a part 18 test starts from a known state (no development notifications or messages).
    /// </summary>
    public async Task ResetMessagingAsync()
    {
        await ExecuteAsync("TRUNCATE messaging.notifications, messaging.outbound_messages, messaging.daily_job_runs, messaging.message_templates CASCADE;");
        await Services.SeedMessagingAsync();
        await ExecuteAsync("TRUNCATE messaging.notifications, messaging.outbound_messages, messaging.daily_job_runs CASCADE;");
        await ExecuteAsync("UPDATE masterdata.settings SET daily_tasks_hour = 7, digest_enabled = true, digest_email = false, customer_message_lang = 'ar'; TRUNCATE public.audit_log, outbox.messages;");
        await Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["settings", "master-data", "message-templates"]);
        await Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase().KeyDeleteAsync("rawaq:events");
        Publisher.Fail = false;
    }


    /// <summary>
    /// Starts a part 22 test from nothing but the documented defaults: the messaging reset (templates at their starting texts, no messages or notifications), the two development quotes
    /// (<c>Q-0001</c> new, <c>Q-0002</c> contacted with a follow-up that is due), the quote settings at 14/2/3/2 and the seven lost reasons active again, with their caches cleared.
    /// </summary>
    public async Task ResetQuoteFollowUpAsync()
    {
        // The conversions of these tests make orders and (for a new phone) customers: the orders reset removes the orders, then the customers made from a quote go too,
        // so a later test that matches a customer by the same phone sees only its own.
        await ExecuteAsync("TRUNCATE sales.quotes CASCADE;");
        await ResetOrdersAsync();
        await ExecuteAsync("DELETE FROM crm.customers WHERE notes LIKE 'من عرض %'");
        await ResetMessagingAsync();
        await ExecuteAsync("UPDATE masterdata.settings SET quote_valid_days = 14, quote_followup_days = 2, quote_expiring_days = 3, quote_reminder_max = 2; DELETE FROM masterdata.lookups WHERE kind = 'lost-reason';");
        await Services.SeedMasterDataAsync();
        await ExecuteAsync("TRUNCATE public.audit_log, outbox.messages; TRUNCATE crm.activities;");
        await Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["quotes", "customers", "settings", "master-data", "lookups", "reports", "message-templates", "activities", "orders"]);
    }

    /// <summary>Empties the CRM tables, seeds them again (the development customers, contacts and activity lines), clears their cache entries, the audit, outbox and event stream.</summary>
    public async Task ResetCrmAsync()
    {
        await ExecuteAsync("TRUNCATE crm.customers, crm.contacts, crm.activities CASCADE; DELETE FROM numbering.counters WHERE scope IN ('order', 'quote', 'invoice', 'receipt');");
        await Services.SeedCrmAsync();
        await Services.SeedSalesAsync();
        await Services.SeedOrdersAsync();
        await ReseedInventoryAsync();
        await Services.SeedOperationsAsync();
        await ExecuteAsync("TRUNCATE public.audit_log, outbox.messages;");
        await Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["customers", "contacts", "activities", "reports", "orders", "quotes", "jobs", "inspections"]);
        await Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase().KeyDeleteAsync("rawaq:events");
        Publisher.Fail = false;
    }

    /// <summary>Empties the quotes (and their lines), resets the quote counter, seeds the two development quotes again and clears caches, audit, outbox and events.</summary>
    public async Task ResetSalesAsync()
    {
        await ExecuteAsync("TRUNCATE sales.quotes CASCADE; DELETE FROM numbering.counters WHERE scope = 'quote';");
        await Services.SeedSalesAsync();
        await ExecuteAsync("TRUNCATE public.audit_log, outbox.messages; TRUNCATE crm.activities;");
        await Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["quotes", "activities", "master-data", "products"]);
        await Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase().KeyDeleteAsync("rawaq:events");
        Publisher.Fail = false;
    }

    /// <summary>
    /// Empties the orders (with their lines and payments, and by cascade the quotes that point at them), resets the order and quote counters, seeds the development quotes
    /// and the 28 development orders again and clears caches, activity, audit, outbox and events, so an orders test starts from the documented seed.
    /// </summary>
    public async Task ResetOrdersAsync()
    {
        await ExecuteAsync("TRUNCATE sales.orders CASCADE; DELETE FROM numbering.counters WHERE scope IN ('order', 'quote', 'invoice', 'receipt');");
        await Services.SeedSalesAsync();
        await Services.SeedOrdersAsync();
        await ReseedInventoryAsync();
        await Services.SeedOperationsAsync();
        await ExecuteAsync("TRUNCATE public.audit_log, outbox.messages; TRUNCATE crm.activities;");
        await Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["orders", "quotes", "customers", "activities", "reports", "eta", "products", "master-data", "jobs", "inspections", "stations", "teams"]);
        await Services.GetRequiredService<IConnectionMultiplexer>().GetDatabase().KeyDeleteAsync("rawaq:events");
        Publisher.Fail = false;
    }

    /// <summary>
    /// Empties the inventory (items, ledger, vouchers, purchase orders and, by the foreign key, the BOM lines), resets the voucher and purchase order counters and seeds the development inventory again:
    /// the 14 items, the BOM lines, ISS-0007..0009 and PO-0001..0003. Clears their cache entries.
    /// </summary>
    public async Task ReseedInventoryAsync()
    {
        await ExecuteAsync("TRUNCATE inventory.stock_items, inventory.vouchers, inventory.purchase_orders CASCADE; DELETE FROM numbering.counters WHERE scope IN ('voucher', 'purchase-order');");
        await Services.SeedInventoryAsync();
        await Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["stock", "stock-moves", "vouchers", "purchase-orders", "boms", "cost-profiles", "eta", "reports"]);
    }

    /// <summary>
    /// Empties the operations tables (stations, teams, jobs, inspections), seeds them again (the four stations, and in development the four teams, ten jobs and twelve inspections on the seed orders)
    /// and clears their cache entries.
    /// </summary>
    public async Task ReseedOperationsAsync()
    {
        await ExecuteAsync("TRUNCATE operations.stations, operations.teams, operations.jobs, operations.inspections CASCADE;");
        await Services.SeedOperationsAsync();
        await Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["stations", "teams", "jobs", "inspections", "orders", "eta", "reports", "master-data"]);
    }

    /// <summary>
    /// Empties the analytics tables (every partition of the page hits and the daily rollup), the live state in Redis (the day counters, sessions, active set, history, sampler lock and the hit stream)
    /// and the <c>analytics</c> cache entries, so a part 10 test starts from a quiet site.
    /// </summary>
    public async Task ResetAnalyticsAsync()
    {
        await ExecuteAsync("TRUNCATE analytics.page_hits, analytics.daily_stats;");
        var redis = Services.GetRequiredService<IConnectionMultiplexer>();
        var db = redis.GetDatabase();
        foreach (var endpoint in redis.GetEndPoints())
        {
            var server = redis.GetServer(endpoint);
            if (server.IsReplica)
            {
                continue;
            }

            foreach (var key in server.Keys(pattern: "an:*").ToArray())
            {
                await db.KeyDeleteAsync(key);
            }
        }

        await db.KeyDeleteAsync("rawaq:analytics");
        await Services.GetRequiredService<ICacheService>().RemoveByTagAsync(["analytics", "reports"]);
    }

    public async Task<long> CountAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(DatabaseConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    public async Task<string> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(DatabaseConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToString(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture)!;
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(DatabaseConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", DatabaseConnectionString);
        builder.UseSetting("ConnectionStrings:Cache", RedisConnectionString);
        builder.UseSetting("OpenApi:Enabled", "true");
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        // The demo owner signs in everywhere without an app; the two-step scenarios (MfaTests) use a host that enforces it.
        builder.UseSetting("Mfa:Enforce", "false");
        builder.UseSetting("Seed:Demo", "true");
        builder.UseSetting("Seed:DemoPassword", DemoPassword);

        // Tests sign in all the time from one address: the shared host allows plenty. The rate-limit scenarios use their own host.
        builder.UseSetting("RateLimiting:Login:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:PublicWrite:Tokens", "100000");
        builder.UseSetting("RateLimiting:PublicWrite:PerMinute", "100000");
        builder.UseSetting("RateLimiting:PublicRead:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:AnalyticsIngest:PermitLimit", "100000");
        builder.UseSetting("RateLimiting:Assistant:Tokens", "100000");
        builder.UseSetting("RateLimiting:Assistant:PerMinute", "100000");
        builder.UseSetting("Analytics:SnapshotCacheMilliseconds", "0");
        builder.UseSetting("Events:ProcessorEnabled", "false");
        builder.UseSetting("Serilog:WriteTo:1:Args:serverUrl", "http://localhost:1");
        builder.UseSetting("Files:Local:Root", Path.Combine(Path.GetTempPath(), "rawaq-tests-files"));

        builder.ConfigureTestServices(services =>
        {
            services.ConfigureDbContext<ApplicationDbContext>(options =>
                options.ReplaceService<IModelCustomizer, ProbeModelCustomizer>().AddInterceptors(Sql));
            services.AddSingleton<IChangeMap, ProbeChangeMap>();

            services.AddTransient<IEndpoint, ProbeEndpoints>();

            services.AddSingleton<RedisStreamPublisher>();
            services.AddSingleton<SwitchableStreamPublisher>();
            services.RemoveAll<IStreamPublisher>();
            services.AddSingleton<IStreamPublisher>(sp => sp.GetRequiredService<SwitchableStreamPublisher>());
        });
    }

    private async Task<Guid> ProvisionAsync(Guid userId)
    {
        var sessionId = Guid.CreateVersion7();
        var grants = Permissions.For(userId);
        var roleId = grants.Count == 0 ? Guid.Parse("00000000-0000-7000-8000-00000000f001") : Guid.CreateVersion7();
        var roleCode = grants.Count == 0 ? "probe-none" : $"probe-{Guid.NewGuid():N}"[..24];
        var perms = string.Concat(grants.Select(p => $"INSERT INTO identity.role_permissions (role_id, perm) VALUES ('{roleId}', '{p}');"));

        await ExecuteAsync($"""
            INSERT INTO identity.roles (id, code, name, name_en, description, color, is_system, created_at)
                VALUES ('{roleId}', '{roleCode}', 'probe {roleCode}', 'probe', '', '#7b7476', false, now())
                ON CONFLICT DO NOTHING;
            {(grants.Count == 0 ? string.Empty : perms)}
            INSERT INTO identity.users (id, email, name, name_en, phone, avatar_color, role_id, status, department, job_title, mfa_enabled,
                    failed_logins, must_change_password, password_hash, password_changed_at, security_stamp, created_at)
                VALUES ('{userId}', '{userId:N}@probe.test', 'Test User', '', '', '#7b7476',
                    (SELECT id FROM identity.roles WHERE code = '{roleCode}'), 'active', '', '', false, 0, false, 'x', now(), 'stamp', now())
                ON CONFLICT DO NOTHING;
            INSERT INTO identity.sessions (id, user_id, device, browser, user_agent, started_at, last_seen_at, expires_at)
                VALUES ('{sessionId}', '{userId}', 'test', 'test', 'test', now(), now(), now() + interval '1 day');
            """);
        return sessionId;
    }

    private const string ProbeSql = """
        CREATE SCHEMA IF NOT EXISTS test;
        CREATE TABLE IF NOT EXISTS test.probe_items (
            id uuid PRIMARY KEY, name text NOT NULL, secret text NOT NULL,
            created_at timestamptz NOT NULL, created_by uuid NULL, updated_at timestamptz NULL, updated_by uuid NULL);
        CREATE TABLE IF NOT EXISTS test.probe_restricted (id uuid PRIMARY KEY, name text NOT NULL);
        CREATE TABLE IF NOT EXISTS test.probe_orders (id uuid PRIMARY KEY, name text NOT NULL);
        """;
}

/// <summary>Permission grants by user for <see cref="ApiFactory.ClientFor"/> (the role the bare user gets).</summary>
public sealed class TestPermissions
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, List<string>> _grants = new();

    public void Grant(Guid userId, string permission) => _grants.GetOrAdd(userId, _ => []).Add(permission);

    public IReadOnlyList<string> For(Guid userId) => _grants.TryGetValue(userId, out var list) ? [.. list.Distinct()] : [];
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
