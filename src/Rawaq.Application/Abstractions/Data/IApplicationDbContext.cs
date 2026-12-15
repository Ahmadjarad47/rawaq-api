using Microsoft.EntityFrameworkCore;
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
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Abstractions.Data;

/// <summary>The query surface handlers use. Each part adds one <c>DbSet&lt;T&gt;</c> per aggregate.</summary>
public interface IApplicationDbContext
{
    DbSet<User> Users { get; }

    DbSet<Role> Roles { get; }

    DbSet<Session> Sessions { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<Lookup> Lookups { get; }

    DbSet<AppSettings> AppSettings { get; }

    DbSet<SiteProject> SiteProjects { get; }

    DbSet<Product> Products { get; }

    DbSet<CostProfile> CostProfiles { get; }

    DbSet<Bom> Boms { get; }

    /// <summary>Part 28: the photos and the 3D model of each product.</summary>
    DbSet<ProductMedia> ProductMedia { get; }

    DbSet<Quote> Quotes { get; }

    DbSet<Order> Orders { get; }

    DbSet<ContractProject> ContractProjects { get; }

    DbSet<ContractorTerms> ContractorTerms { get; }

    DbSet<StockItem> StockItems { get; }

    DbSet<StockMove> StockMoves { get; }

    DbSet<Voucher> Vouchers { get; }

    DbSet<PurchaseOrder> PurchaseOrders { get; }

    DbSet<Station> Stations { get; }

    DbSet<Inspection> Inspections { get; }

    DbSet<Team> Teams { get; }

    DbSet<Job> Jobs { get; }

    DbSet<Survey> Surveys { get; }

    /// <summary>Read only: the page hits of the web analytics (part 10) are written by binary COPY, never through the context.</summary>
    DbSet<PageHit> PageHits { get; }

    DbSet<Customer> Customers { get; }

    DbSet<Notification> Notifications { get; }

    DbSet<NotificationRead> NotificationReads { get; }

    DbSet<MessageTemplate> MessageTemplates { get; }

    DbSet<OutboundMessage> OutboundMessages { get; }

    DbSet<DailyJobRun> DailyJobRuns { get; }

    DbSet<Conversation> Conversations { get; }

    DbSet<ConversationMessage> ConversationMessages { get; }

    DbSet<Contact> Contacts { get; }

    DbSet<Rawaq.Domain.Crm.Activity> Activities { get; }

    /// <summary>Read only: the audit log is written by the server (interceptor and <c>IAuditTrail</c>), never by handlers.</summary>
    DbSet<AuditLogEntry> AuditLog { get; }

    /// <summary>Read only: the backup container writes the runs with psql (part 26).</summary>
    DbSet<BackupRun> BackupRuns { get; }

    /// <summary>The price history of the stock items (part 23): append only.</summary>
    DbSet<CostChange> CostChanges { get; }

    /// <summary>The lines the margin watch already told the staff about (part 23, R13).</summary>
    DbSet<MarginAlertMark> MarginAlertMarks { get; }
    DbSet<DoorUnit> DoorUnits { get; }

    DbSet<ServiceTicket> ServiceTickets { get; }

    DbSet<Review> Reviews { get; }

    /// <summary>The public holidays the delivery calendar marks (part 16).</summary>
    DbSet<Holiday> Holidays { get; }
    /// <summary>Part 15: the attachments of every record (photos, documents, signatures).</summary>
    DbSet<Attachment> Attachments { get; }

    /// <summary>Part 17: the technicians' notes on jobs and visits.</summary>
    DbSet<FieldNote> FieldNotes { get; }

    /// <summary>Part 17: the idempotency keys of the technician app writes.</summary>
    DbSet<TechRequest> TechRequests { get; }

    DbSet<TEntity> Set<TEntity>()
        where TEntity : class;
}
