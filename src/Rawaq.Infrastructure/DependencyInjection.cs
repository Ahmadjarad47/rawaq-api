using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Infrastructure.Authentication;
using Rawaq.Infrastructure.Caching;
using Rawaq.Infrastructure.Events;
using Rawaq.Infrastructure.Persistence;
using Rawaq.Infrastructure.Persistence.Auditing;
using Rawaq.Infrastructure.Persistence.Interceptors;
using Rawaq.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Rawaq.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var database = configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("Connection string 'Database' is not configured.");
        var cache = configuration.GetConnectionString("Cache")
            ?? throw new InvalidOperationException("Connection string 'Cache' is not configured.");

        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<IUserContext, UserContext>();

        AddPersistence(services, database);
        services.AddEmployeeAuthentication(configuration);

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = cache;
            options.InstanceName = "rawaq:";
        });
        services.AddSingleton<ICacheService, RedisCacheService>();

        services.AddHealthChecks()
            .AddNpgSql(database, name: "postgresql")
            .AddRedis(cache, name: "redis");

        return services;
    }

    private static void AddPersistence(IServiceCollection services, string connectionString)
    {
        services.AddScoped<DomainEventsDispatcher>();
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<AuditLogInterceptor>();
        services.AddScoped<DomainEventsInterceptor>();

        // Interceptor order matters: stamp created/updated first, then audit (so "after" includes the stamps).
        services.AddDbContext<ApplicationDbContext>((sp, options) => options
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "public");
                npgsql.EnableRetryOnFailure(maxRetryCount: 3);
            })
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(
                sp.GetRequiredService<AuditableEntityInterceptor>(),
                sp.GetRequiredService<AuditLogInterceptor>(),
                sp.GetRequiredService<DomainEventsInterceptor>()));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>
    /// What every installation needs (built-in roles, the administrator, the company) and, with <c>Seed:Demo</c>,
    /// demo data. One seeder per part, in dependency order.
    /// </summary>
    public static async Task SeedDatabaseAsync(this IServiceProvider services, IConfiguration configuration)
    {
        await PeopleSeeder.SeedAsync(services, configuration);
        await OrganizationSeeder.SeedAsync(services, configuration);
        await BomSeeder.SeedAsync(services, configuration);
        await ProductionSeeder.SeedAsync(services, configuration);
        await InventorySeeder.SeedAsync(services, configuration);
        await LinksSeeder.SeedAsync(services, configuration);
    }

    /// <summary>Applies pending EF Core migrations. Used at startup in development and docker-compose.</summary>
    public static async Task ApplyMigrationsAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();
    }
}
