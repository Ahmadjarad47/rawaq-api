using Microsoft.AspNetCore.TestHost;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Rawaq.Api.Endpoints;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Infrastructure.Outbox;
using Rawaq.Infrastructure.Persistence;
using Rawaq.IntegrationTests.Foundation.Probe;
using StackExchange.Redis;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace Rawaq.IntegrationTests.Infrastructure;

/// <summary>
/// Starts PostgreSQL and Redis containers once per test run (same images as docker-compose.yml) and hosts the real API against them.
/// The main host does not run the outbox processor: tests publish with <see cref="DrainOutboxAsync"/> so they are deterministic;
/// the processor itself is tested on hosts created with <see cref="CreateHost"/>. Test-only probe tables, endpoints and a
/// ChangeMap stand in for a business entity until part 01+ adds real ones.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("rawaq_tests")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7").Build();

    private readonly FakePermissionResolver _permissions = new();

    public string DatabaseConnectionString => _postgres.GetConnectionString();

    public string RedisConnectionString => _redis.GetConnectionString();

    public FakePermissionResolver Permissions => _permissions;

    /// <summary>A second, empty database on the same server, for migration tests.</summary>
    public string EmptyDatabaseConnectionString =>
        new NpgsqlConnectionStringBuilder(DatabaseConnectionString) { Database = "rawaq_migrations" }.ConnectionString;

    public SwitchableStreamPublisher Publisher => Services.GetRequiredService<SwitchableStreamPublisher>();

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
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask());
    }

    /// <summary>A client signed in as the given user (Bearer access token).</summary>
    public HttpClient ClientFor(Guid userId, WebApplicationFactory<Program>? host = null)
    {
        var client = (host ?? this).CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(userId));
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
        await using var connection = new NpgsqlConnection(DatabaseConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "TRUNCATE test.probe_items, test.probe_restricted, public.audit_log, outbox.messages, numbering.counters;", connection);
        await command.ExecuteNonQueryAsync();

        var redis = Services.GetRequiredService<IConnectionMultiplexer>();
        await redis.GetDatabase().KeyDeleteAsync("rawaq:events");
        Publisher.Fail = false;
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
        builder.UseSetting("Jwt:SigningKey", TestTokens.SigningKey);
        builder.UseSetting("Events:ProcessorEnabled", "false");
        builder.UseSetting("Serilog:WriteTo:1:Args:serverUrl", "http://localhost:1");

        builder.ConfigureTestServices(services =>
        {
            services.ConfigureDbContext<ApplicationDbContext>(options =>
                options.ReplaceService<IModelCustomizer, ProbeModelCustomizer>());
            services.AddSingleton<IChangeMap, ProbeChangeMap>();
            services.AddTransient<IEndpoint, ProbeEndpoints>();

            services.RemoveAll<IPermissionResolver>();
            services.AddSingleton<IPermissionResolver>(_permissions);

            services.AddSingleton<RedisStreamPublisher>();
            services.AddSingleton<SwitchableStreamPublisher>();
            services.RemoveAll<IStreamPublisher>();
            services.AddSingleton<IStreamPublisher>(sp => sp.GetRequiredService<SwitchableStreamPublisher>());
        });
    }

    private const string ProbeSql = """
        CREATE SCHEMA IF NOT EXISTS test;
        CREATE TABLE IF NOT EXISTS test.probe_items (
            id uuid PRIMARY KEY, name text NOT NULL, secret text NOT NULL,
            created_at timestamptz NOT NULL, created_by uuid NULL, updated_at timestamptz NULL, updated_by uuid NULL);
        CREATE TABLE IF NOT EXISTS test.probe_restricted (id uuid PRIMARY KEY, name text NOT NULL);
        """;
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
