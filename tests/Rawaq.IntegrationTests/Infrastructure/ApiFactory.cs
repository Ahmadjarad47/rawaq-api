using System.Net.Http.Headers;
using System.Net.Http.Json;
using Rawaq.Api.Endpoints;
using Rawaq.Infrastructure;
using Rawaq.Infrastructure.Persistence;
using Rawaq.IntegrationTests.Probe;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace Rawaq.IntegrationTests.Infrastructure;

/// <summary>
/// Starts PostgreSQL and Redis containers once per test run and hosts the real API against them,
/// seeded with the demo organization (spec 01 §7). The foundation part adds a test-only "probe" table and
/// endpoints (see <see cref="ProbeItem"/>) to exercise audit, ETag and error handling.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@factory.example";
    public const string AdminPassword = "Admin12345";
    public const string DemoPassword = "Demo12345";

    // Same images as docker-compose.yml.
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("rawaq_tests")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7").Build();

    public string DatabaseConnectionString => _postgres.GetConnectionString();

    /// <summary>A second, empty database on the same server, for migration tests.</summary>
    public string EmptyDatabaseConnectionString =>
        new Npgsql.NpgsqlConnectionStringBuilder(DatabaseConnectionString) { Database = "rawaq_migrations" }.ConnectionString;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());
        await _postgres.ExecScriptAsync("CREATE DATABASE rawaq_migrations;");

        // The probe table is not part of the migrations, so the test database is created from the model.
        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();
        }

        await Services.SeedDatabaseAsync(Services.GetRequiredService<IConfiguration>());
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask());
    }

    /// <summary>Empties the probe and audit tables so a test starts from a known state.</summary>
    public async Task ResetDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync("TRUNCATE test.probe_items, public.audit_log;");
    }

    /// <summary>A client signed in as the given employee (Bearer access token).</summary>
    public async Task<HttpClient> SignedInClientAsync(string email, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync(new Uri("/api/v1/auth/login", UriKind.Relative), new { email, password });
        response.EnsureSuccessStatusCode();

        var session = await response.Content.ReadFromJsonAsync<SessionDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.AccessToken);
        return client;
    }

    public Task<HttpClient> AdminClientAsync() => SignedInClientAsync(AdminEmail, AdminPassword);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", DatabaseConnectionString);
        builder.UseSetting("ConnectionStrings:Cache", _redis.GetConnectionString());
        builder.UseSetting("OpenApi:Enabled", "true");
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.UseSetting("Seed:OnStartup", "false");
        builder.UseSetting("Seed:Demo", "true");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:DemoPassword", DemoPassword);
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789-abcdef");
        builder.UseSetting("RateLimiting:AuthPerMinute", "1000");
        builder.UseSetting("Serilog:WriteTo:1:Args:serverUrl", "http://localhost:1");

        builder.ConfigureServices(services =>
        {
            services.ConfigureDbContext<ApplicationDbContext>(options =>
                options.ReplaceService<IModelCustomizer, ProbeModelCustomizer>());
            services.AddTransient<IEndpoint, ProbeEndpoints>();
        });
    }
}

public sealed record SessionDto(string AccessToken, DateTimeOffset ExpiresAt, bool MustChangePassword);

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
