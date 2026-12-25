using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Abstractions.Analytics;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Infrastructure.Analytics;
using Rawaq.Infrastructure.Authentication;
using Rawaq.Infrastructure.Caching;
using Rawaq.Infrastructure.Events;
using Rawaq.Infrastructure.Health;
using Rawaq.Infrastructure.Catalog;
using Rawaq.Infrastructure.Crm;
using Rawaq.Infrastructure.Sales;
using Rawaq.Infrastructure.Inventory;
using Rawaq.Infrastructure.Operations;
using Rawaq.Infrastructure.Ops;
using Rawaq.Infrastructure.Messaging;
using Rawaq.Application.Abstractions.Inventory;
using Rawaq.Application.Abstractions.Ops;
using Rawaq.Application.Features.Ops.Backups.Common;
using Rawaq.Infrastructure.Identity;
using Rawaq.Infrastructure.MasterData;
using Rawaq.Infrastructure.Seeding;
using Rawaq.Infrastructure.Outbox;
using Rawaq.Infrastructure.Persistence;
using Rawaq.Infrastructure.Persistence.Auditing;
using Rawaq.Infrastructure.Persistence.Interceptors;
using Rawaq.Infrastructure.Persistence.Locking;
using Rawaq.Infrastructure.Persistence.Numbering;
using Rawaq.Infrastructure.Time;
using Rawaq.Infrastructure.Persistence.Outbox;
using Anthropic;
using Rawaq.Application.Abstractions.Assistant;
using Rawaq.Infrastructure.Assistant;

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
        services.AddSingleton<IClock, SystemClock>();
        services.AddHttpContextAccessor();
        services.AddScoped<IUserContext, UserContext>();
        services.AddJwtAuthentication(configuration);

        AddPersistence(services, database);
        services.AddRedisAndCaching(cache);
        AddEvents(services, configuration);
        AddIdentity(services);
        AddMasterData(services);
        AddCatalog(services);
        AddCrm(services, configuration);
        AddAssistant(services, configuration);
        AddSales(services);
        AddInventory(services);
        AddOperations(services);
        AddOps(services, configuration);
        AddMessaging(services, configuration);
        AddAftersales(services, configuration);
        AddAnalytics(services, configuration);
        AddFiles(services, configuration);

        services.AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgresql", tags: ["ready"])
            .AddCheck<RedisHealthCheck>("redis", tags: ["ready"])
            .AddCheck<OutboxLagHealthCheck>("outbox", tags: ["ready"])
            .AddCheck<FileStoreHealthCheck>("files", tags: ["ready"])
            .AddCheck<BackupHealthCheck>("backup", tags: ["ops"]);

        return services;
    }

    private static void AddPersistence(IServiceCollection services, string connectionString)
    {
        // One data source (connection pool, max 100) shared by EF, the outbox processor and the health checks.
        services.AddSingleton(_ => new NpgsqlDataSourceBuilder(connectionString)
        {
            ConnectionStringBuilder = { MaxPoolSize = 100 },
        }.Build());

        // Interceptors keep per-save state, so they are scoped (one per DbContext): the context is scoped, not pooled.
        services.AddSingleton<ChangeMapRegistry>();
        services.AddHostedService<ChangeMapValidator>();
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<AuditLogInterceptor>();
        services.AddScoped<OutboxInterceptor>();
        services.AddScoped<CacheInvalidationInterceptor>();

        // Order matters: stamp created/updated, audit (so "after" has the stamps), write the outbox, then queue cache invalidation.
        services.AddDbContext<ApplicationDbContext>((sp, options) => options
            .UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>(), npgsql =>
            {
                npgsql.MigrationsHistoryTable("__ef_migrations_history", Schemas.Public);
                npgsql.EnableRetryOnFailure(maxRetryCount: 3);

                // Explicit (and EF's default): a query that loads several collections (a user's role permissions and overrides)
                // stays one statement, one consistent snapshot. A query that is better split says AsSplitQuery() itself.
                npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery);
            })
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(
                sp.GetRequiredService<AuditableEntityInterceptor>(),
                sp.GetRequiredService<AuditLogInterceptor>(),
                sp.GetRequiredService<OutboxInterceptor>(),
                sp.GetRequiredService<CacheInvalidationInterceptor>()));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IRawSql, Rawaq.Infrastructure.Insights.RawSql>();
        services.AddScoped<IDbLocks, DbLocks>();
        services.AddScoped<INumberAllocator, NumberAllocator>();

        // Documents (part 13): the PDF layout (QuestPDF) and the Excel writer (ClosedXML), both stateless.
        services.AddSingleton<Rawaq.Application.Abstractions.Documents.IDocumentRenderer, Rawaq.Infrastructure.Documents.QuestPdfDocumentRenderer>();
        services.AddSingleton<Rawaq.Application.Abstractions.Documents.IWorkbookWriter, Rawaq.Infrastructure.Documents.ClosedXmlWorkbookWriter>();
        services.AddScoped<IAuditTrail, AuditTrail>();
        services.AddScoped<IEventPublisher, EventPublisher>();
    }

    /// <summary>Part 01: passwords, tokens, the cached access (permissions) and the real permission resolver, sessions, seeding.</summary>
    private static void AddIdentity(IServiceCollection services)
    {
        services.AddSingleton<Application.Abstractions.Authentication.IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IMfaPolicy, MfaPolicy>();
        services.AddSingleton<IMfaSecretProtector, MfaSecretProtector>();
        services.AddSingleton<Rawaq.Application.Abstractions.Documents.IQrCodeRenderer, Rawaq.Infrastructure.Documents.QrCodeRenderer>();
        services.AddSingleton<IAccessService, AccessService>();
        services.AddSingleton<IPermissionResolver, AccessPermissionResolver>();
        services.AddSingleton<SessionValidator>();
        services.AddSingleton<IChangeMap, IdentityChangeMap>();
        services.AddSingleton<SessionCleanupService>();
        services.AddHostedService(sp => sp.GetRequiredService<SessionCleanupService>());
        services.AddScoped<IdentitySeeder>();
    }

    /// <summary>Part 02: the ChangeMap (topics lookups, settings, site-projects) and the idempotent seeder.</summary>
    private static void AddMasterData(IServiceCollection services)
    {
        services.AddSingleton<IChangeMap, MasterDataChangeMap>();
        services.AddScoped<MasterDataSeeder>();
    }

    /// <summary>Part 03: the ChangeMap (topics products, cost-profiles, boms) and the idempotent seeder. Part 28: the daily media sweeper (R16).</summary>
    private static void AddCatalog(IServiceCollection services)
    {
        services.AddSingleton<IChangeMap, CatalogChangeMap>();
        services.AddScoped<CatalogSeeder>();
        services.AddSingleton<CatalogMediaSweeper>();
        services.AddHostedService(sp => sp.GetRequiredService<CatalogMediaSweeper>());
    }

    /// <summary>
    /// Part 11: the limits and the model. With <c>Anthropic:ApiKey</c> set the Claude client is used; without it the assistant is off (R1) and the app still starts.
    /// </summary>
    private static void AddAssistant(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(configuration.GetSection(AssistantSettings.Section).Get<AssistantSettings>() ?? new AssistantSettings());
        var anthropic = configuration.GetSection(AnthropicOptions.Section).Get<AnthropicOptions>() ?? new AnthropicOptions();
        services.AddSingleton(anthropic);
        if (!anthropic.IsConfigured)
        {
            services.AddSingleton<IAssistantModel, DisabledAssistantModel>();
            return;
        }

        services.AddSingleton<IAnthropicClient>(_ => new AnthropicClient
        {
            ApiKey = anthropic.ApiKey,
            Timeout = TimeSpan.FromSeconds(anthropic.TimeoutSeconds),
            MaxRetries = 2,
        });
        services.AddSingleton<IAssistantModel, AnthropicAssistantModel>();
    }

    /// <summary>Part 26: the backup thresholds, the health check, the hourly watch and the alert sink (a log line and an in-app notification).</summary>
    private static void AddOps(IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(BackupThresholds.Section);
        services.AddSingleton(new BackupThresholds(
            TimeSpan.FromHours(section.GetValue("BackupStaleHours", 26d)),
            TimeSpan.FromDays(section.GetValue("RestoreTestStaleDays", 8d))));
        services.AddSingleton<IBackupAlerts, NotifyingBackupAlerts>();
        services.AddSingleton<BackupWatchService>();
        services.AddHostedService(sp => sp.GetRequiredService<BackupWatchService>());
    }

    /// <summary>Part 04: the ChangeMap (customers, contacts, activities), the activity log, the nightly retention job and the development seeder.</summary>
    private static void AddCrm(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ActivityOptions>(configuration.GetSection(ActivityOptions.Section));
        services.AddSingleton<IChangeMap, CrmChangeMap>();
        services.AddScoped<IActivityLog, ActivityLog>();
        services.AddSingleton<ActivityRetentionService>();
        services.AddHostedService(sp => sp.GetRequiredService<ActivityRetentionService>());
        services.AddScoped<CrmSeeder>();
    }

    /// <summary>Parts 05, 06 and 20: the ChangeMap (topics quotes, orders, projects, contractor-pricing) and the development seeders.</summary>
    private static void AddSales(IServiceCollection services)
    {
        services.AddSingleton<IChangeMap, SalesChangeMap>();
        services.AddScoped<SalesSeeder>();
        services.AddScoped<OrderSeeder>();
        services.AddScoped<ProjectSeeder>();
    }

    /// <summary>Part 07: the ChangeMap (topics stock, stock-moves, vouchers, purchase-orders), the row locks and the development seeder.</summary>
    private static void AddInventory(IServiceCollection services)
    {
        services.AddSingleton<IChangeMap, InventoryChangeMap>();
        services.AddScoped<IStockLocks, StockLocks>();
        services.AddScoped<InventorySeeder>();
    }

    /// <summary>Part 08: the ChangeMap (topics stations, inspections, teams, jobs) and the seeder (the stations always, the rest in development).</summary>
    private static void AddOperations(IServiceCollection services)
    {
        services.AddSingleton<IChangeMap, OperationsChangeMap>();
        services.AddScoped<OperationsSeeder>();
        services.AddScoped<SurveySeeder>();
        services.AddScoped<QuoteFollowUpSeeder>();
    }

    /// <summary>
    /// Part 10: the live web analytics. The hit script and the snapshot over Redis, the queue and the batch writer (binary COPY), the stream broker with its pulse and sampler loops,
    /// the partition and rollup jobs, and the development traffic generator (off unless <c>Analytics:DevTraffic</c>).
    /// </summary>
    private static void AddAnalytics(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AnalyticsOptions>(configuration.GetSection(AnalyticsOptions.Section));
        services.TryAddSingleton<IAnalyticsLiveState, RedisAnalyticsLiveState>();
        services.AddSingleton<PageHitChannel>();
        services.AddSingleton<IPageHitSink>(sp => sp.GetRequiredService<PageHitChannel>());
        services.AddSingleton<PageHitBatchWriter>();
        services.AddHostedService(sp => sp.GetRequiredService<PageHitBatchWriter>());
        services.AddSingleton<AnalyticsSnapshotService>();
        services.AddSingleton<AnalyticsBroker>();
        services.AddHostedService(sp => sp.GetRequiredService<AnalyticsBroker>());
        services.AddHostedService<AnalyticsPulseService>();
        services.AddSingleton<ActiveHistorySampler>();
        services.AddHostedService(sp => sp.GetRequiredService<ActiveHistorySampler>());
        services.AddSingleton<AnalyticsPartitions>();
        services.AddHostedService<AnalyticsPartitionJob>();
        services.AddSingleton<AnalyticsRollup>();
        services.AddHostedService<AnalyticsRollupJob>();
        services.AddHostedService<DevTrafficGenerator>();
    }

    /// <summary>Part 19: the ChangeMap (topics door-units, service-tickets) and the development seeder.</summary>
    private static void AddAftersales(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IChangeMap, Rawaq.Infrastructure.Aftersales.AftersalesChangeMap>();
        services.AddScoped<AftersalesSeeder>();
        services.AddScoped<ReviewSeeder>();
        services.AddSingleton<Rawaq.Application.Abstractions.PublicSite.IPublicSiteLinks>(_ => new Rawaq.Infrastructure.PublicSite.PublicSiteLinks(configuration["PublicSite:BaseUrl"] ?? string.Empty));
    }

    /// <summary>Part 18: the ChangeMap (topics messages, message-templates).</summary>
    private static void AddMessaging(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MessagingOptions>(configuration.GetSection(MessagingOptions.Section));
        services.AddSingleton<IChangeMap, MessagingChangeMap>();
        services.AddSingleton<IMessagingChannels, MessagingChannels>();
        services.AddHttpClient(WhatsAppCloudChannel.ClientName, client => client.Timeout = TimeSpan.FromSeconds(20));
        services.AddScoped<IMessageChannel, WhatsAppCloudChannel>();
        services.AddScoped<IMessageChannel, SmtpEmailChannel>();
        services.AddSingleton<DailyTaskRunner>();
        services.AddSingleton<IDailyTaskRunner>(sp => sp.GetRequiredService<DailyTaskRunner>());
        services.AddHostedService(sp => sp.GetRequiredService<DailyTaskRunner>());
        services.AddSingleton<OutboundMessageSender>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboundMessageSender>());
        services.AddScoped<MessagingSeeder>();
        services.AddScoped<MarginWatchSeeder>();
    }

    /// <summary>
    /// Part 15: the ChangeMap (topic files), the image processor (SkiaSharp) and the file store: the local folder by default, an S3-compatible bucket when Files:Provider is s3.
    /// Part 28: the same store is the readiness probe (<see cref="Rawaq.Infrastructure.Files.IFileStoreProbe"/>, the health check <c>files</c>).
    /// </summary>
    private static void AddFiles(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IChangeMap, Rawaq.Infrastructure.Files.FilesChangeMap>();
        services.AddSingleton<Rawaq.Application.Abstractions.Files.IImageProcessor, Rawaq.Infrastructure.Files.SkiaImageProcessor>();
        var options = configuration.GetSection(Rawaq.Infrastructure.Files.FileStorageOptions.Section).Get<Rawaq.Infrastructure.Files.FileStorageOptions>() ?? new();
        if (string.Equals(options.Provider, "s3", StringComparison.OrdinalIgnoreCase))
        {
            var s3 = options.S3;
            services.AddSingleton<Amazon.S3.IAmazonS3>(_ => Rawaq.Infrastructure.Files.S3FileStore.CreateClient(s3));
            services.AddSingleton(sp => new Rawaq.Infrastructure.Files.S3FileStore(sp.GetRequiredService<Amazon.S3.IAmazonS3>(), s3.Bucket));
            services.AddSingleton<Rawaq.Application.Abstractions.Files.IFileStore>(sp => sp.GetRequiredService<Rawaq.Infrastructure.Files.S3FileStore>());
            services.AddSingleton<Rawaq.Infrastructure.Files.IFileStoreProbe>(sp => sp.GetRequiredService<Rawaq.Infrastructure.Files.S3FileStore>());
        }
        else
        {
            services.AddSingleton(_ => new Rawaq.Infrastructure.Files.LocalFileStore(options.Local.Root));
            services.AddSingleton<Rawaq.Application.Abstractions.Files.IFileStore>(sp => sp.GetRequiredService<Rawaq.Infrastructure.Files.LocalFileStore>());
            services.AddSingleton<Rawaq.Infrastructure.Files.IFileStoreProbe>(sp => sp.GetRequiredService<Rawaq.Infrastructure.Files.LocalFileStore>());
        }
    }

    private static void AddEvents(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EventsOptions>(configuration.GetSection(EventsOptions.Section));
        services.AddSingleton<IEventTicketService, RedisTicketService>();
        services.TryAddSingleton<IStreamPublisher, RedisStreamPublisher>();
        services.AddSingleton<OutboxSignal>();
        services.AddSingleton<OutboxBatchProcessor>();
        services.AddHostedService<OutboxProcessor>();
        services.AddSingleton<OutboxCleanupService>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxCleanupService>());
        services.AddSingleton<EventStreamBroker>();
        services.AddHostedService(sp => sp.GetRequiredService<EventStreamBroker>());
    }

    /// <summary>Applies pending EF Core migrations. Used at startup in development and docker-compose.</summary>
    public static async Task ApplyMigrationsAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();
    }
}
