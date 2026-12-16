using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Files;
using Rawaq.Domain.Analytics;
using Rawaq.Domain.Assistant;
using Rawaq.Domain.Auditing;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.Messaging;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Ops;
using Rawaq.Domain.Sales;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;
using Rawaq.Infrastructure.Persistence.Auditing;
using Rawaq.Infrastructure.Persistence.Interceptors;
using Rawaq.Infrastructure.Persistence.Numbering;
using Rawaq.Infrastructure.Persistence.Outbox;

namespace Rawaq.Infrastructure.Persistence;

/// <summary>
/// The single EF Core context over PostgreSQL. Each part maps its tables in its own schema through
/// <c>IEntityTypeConfiguration</c> classes (found by assembly scan) and adds <c>DbSet</c> properties.
/// <para>
/// It is scoped, not pooled: the interceptors keep per-save state (pending cache tags, outbox changes, audit rows),
/// so each context gets its own. Every save runs inside a transaction (<see cref="SaveChangesAsync(bool, CancellationToken)"/>).
/// </para>
/// </summary>
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options), IUnitOfWork, IApplicationDbContext, IAfterCommitScope
{
    private readonly AfterCommitQueue _afterCommit = new();

    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    public DbSet<BackupRun> BackupRuns => Set<BackupRun>();

    public DbSet<CostChange> CostChanges => Set<CostChange>();

    public DbSet<MarginAlertMark> MarginAlertMarks => Set<MarginAlertMark>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Lookup> Lookups => Set<Lookup>();

    public DbSet<AppSettings> AppSettings => Set<AppSettings>();

    public DbSet<SiteProject> SiteProjects => Set<SiteProject>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<CostProfile> CostProfiles => Set<CostProfile>();

    public DbSet<Bom> Boms => Set<Bom>();

    public DbSet<ProductMedia> ProductMedia => Set<ProductMedia>();

    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<ContractProject> ContractProjects => Set<ContractProject>();

    public DbSet<ContractorTerms> ContractorTerms => Set<ContractorTerms>();

    public DbSet<StockItem> StockItems => Set<StockItem>();

    public DbSet<StockMove> StockMoves => Set<StockMove>();

    public DbSet<Voucher> Vouchers => Set<Voucher>();

    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();

    public DbSet<Station> Stations => Set<Station>();

    public DbSet<Inspection> Inspections => Set<Inspection>();

    public DbSet<Team> Teams => Set<Team>();

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<Survey> Surveys => Set<Survey>();

    public DbSet<PageHit> PageHits => Set<PageHit>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<NotificationRead> NotificationReads => Set<NotificationRead>();

    public DbSet<MessageTemplate> MessageTemplates => Set<MessageTemplate>();

    public DbSet<OutboundMessage> OutboundMessages => Set<OutboundMessage>();

    public DbSet<DailyJobRun> DailyJobRuns => Set<DailyJobRun>();

    public DbSet<Conversation> Conversations => Set<Conversation>();

    public DbSet<ConversationMessage> ConversationMessages => Set<ConversationMessage>();

    public DbSet<Contact> Contacts => Set<Contact>();

    public DbSet<Activity> Activities => Set<Activity>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<DoorUnit> DoorUnits => Set<DoorUnit>();

    public DbSet<ServiceTicket> ServiceTickets => Set<ServiceTicket>();

    public DbSet<Review> Reviews => Set<Review>();

    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<Attachment> Attachments => Set<Attachment>();

    public DbSet<FieldNote> FieldNotes => Set<FieldNote>();

    public DbSet<TechRequest> TechRequests => Set<TechRequest>();

    public DbSet<NumberCounter> NumberCounters => Set<NumberCounter>();

    public void RunAfterCommit(Func<Task> work) => _afterCommit.Add(work);

    public IReadOnlyList<Func<Task>> TakeAfterCommit() => _afterCommit.Take();

    /// <summary>Saves inside a transaction: the ambient one, or a new one that is committed before this returns.</summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        if (Database.CurrentTransaction is not null)
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        var saved = await Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            TakeAfterCommit();
            await using var transaction = await Database.BeginTransactionAsync(token);
            var count = await base.SaveChangesAsync(acceptAllChangesOnSuccess, token);
            await transaction.CommitAsync(token);
            return count;
        }, cancellationToken);

        await RunAfterCommitAsync();
        return saved;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Use SaveChangesAsync: every save runs in a transaction that writes the outbox.");

    public async Task<TResult> InTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> work, CancellationToken cancellationToken = default)
        where TResult : Result
    {
        if (Database.CurrentTransaction is not null)
        {
            // Already inside a unit of work: join it, the outer one decides the outcome.
            return await work(cancellationToken);
        }

        var outcome = await Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            // A re-run starts from nothing: the delegate must load what it uses.
            ChangeTracker.Clear();
            TakeAfterCommit();

            await using var transaction = await Database.BeginTransactionAsync(token);
            var result = await work(token);
            if (result.IsFailure)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                TakeAfterCommit();
                return result;
            }

            await transaction.CommitAsync(token);
            return result;
        }, cancellationToken);

        if (outcome.IsSuccess)
        {
            await RunAfterCommitAsync();
        }

        return outcome;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AssemblyReference).Assembly);
        ApplyEntityConventions(modelBuilder);
    }

    /// <summary>
    /// Rules every <see cref="Entity"/> gets without repeating them in each configuration: ids come from the domain,
    /// <c>Version</c> is PostgreSQL <c>xmin</c> (optimistic concurrency), domain events are not columns. Idempotent.
    /// </summary>
    public static void ApplyEntityConventions(ModelBuilder modelBuilder)
    {
        var roots = modelBuilder.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && !t.IsOwned() && t.ClrType.IsAssignableTo(typeof(Entity)))
            .Select(t => t.ClrType)
            .ToList();

        foreach (var type in roots)
        {
            var entity = modelBuilder.Entity(type);
            entity.Property(nameof(Entity.Id)).ValueGeneratedNever();
            entity.Ignore(nameof(Entity.DomainEvents));
            entity.Property(nameof(Entity.Version)).IsRowVersion();
        }
    }

    private async Task RunAfterCommitAsync()
    {
        // The transaction is closed here, so the side effects may query the database again.
        foreach (var effect in TakeAfterCommit())
        {
            await effect();
        }
    }
}
