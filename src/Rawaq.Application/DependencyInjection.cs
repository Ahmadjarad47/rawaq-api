using System.Globalization;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Rawaq.Application.Abstractions.MasterData;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Rawaq.Application.Abstractions.Inventory;
using Rawaq.Application.Behaviors;
using Rawaq.Application.Common.Usage;
using Rawaq.Application.Features.Catalog.Boms.Common;
using Rawaq.Application.Abstractions.Crm;
using Rawaq.Application.Features.Catalog.Media.Common;
using Rawaq.Application.Features.Catalog.Products.Common;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Application.Features.Insights.MarginWatch.Common;
using Rawaq.Application.Features.Inventory.StockMoves.Common;
using Rawaq.Application.Features.Inventory.Vouchers.Common;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.Operations;
using Rawaq.Application.Features.Operations.Inspections.Common;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Application.Features.Operations.Surveys.Common;
using Rawaq.Application.Features.Operations.Teams.Common;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Sales;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Crm;
using Rawaq.Application.Features.MasterData.Lookups.Common;
using Rawaq.Application.Features.MasterData.Public.Common;
using Rawaq.Application.Features.Identity.Auth.Common;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Application.Features.Identity.Users.Common;

using Rawaq.Application.Features.Assistant.Questions.Common;
using Rawaq.Application.Features.Assistant.Tools.Common;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Digest.Common;

namespace Rawaq.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Mediator is source generated: handlers are discovered at compile time, no reflection at runtime.
        // Pipeline order (outer -> inner): logging -> validation -> transaction -> query caching -> handler.
        services.AddMediator((Mediator.MediatorOptions options) =>
        {
            options.ServiceLifetime = ServiceLifetime.Scoped;
            options.Assemblies = [typeof(AssemblyReference)];
            options.PipelineBehaviors =
            [
                typeof(LoggingBehavior<,>),
                typeof(ValidationBehavior<,>),
                typeof(TransactionBehavior<,>),
                typeof(QueryCachingBehavior<,>),
            ];
        });

        // Default FluentValidation messages in Arabic, whatever the server culture is.
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("ar");

        services.AddValidatorsFromAssembly(typeof(AssemblyReference).Assembly, ServiceLifetime.Scoped, includeInternalTypes: true);

        // Identity (part 01): shared guards and the session revoker used by several commands.
        services.AddScoped<UserGuards>();
        services.AddScoped<SessionRevoker>();
        services.AddScoped<MfaVerifier>();
        services.AddScoped<Reauthentication>();

        // Master data (part 02): the cached reader and the usage counters that guard lookup deletes. Later parts add their own counters.
        services.AddScoped<IMasterDataReader, MasterDataReader>();
        services.AddLookupUsageCounter<CheckItemUsageCounter>();
        services.AddLookupUsageCounter<SiteProjectUsageCounter>();

        // Catalog (part 03): products count as users of door types, families and colours; the stock reader is replaced by part 07.
        services.AddLookupUsageCounter<ProductUsageCounter>();
        services.AddScoped<IStockItemReader, StockItemReader>();
        services.AddScoped<BomCosting>();

        // Product media (part 28): live photos count as users of door colours; the upload (checks, processing, the files then the row); the media on the product responses.
        services.AddLookupUsageCounter<ProductMediaUsageCounter>();
        services.AddScoped<ProductMediaService>();
        services.AddScoped<ProductMediaReader>();

        // CRM (part 04): customers count as users of customer types; the order statistics are the orders part (06) below.
        services.AddLookupUsageCounter<CustomerTypeUsageCounter>();
        services.AddScoped<ICustomerPhoneMatcher, CustomerPhoneMatcher>();

        // Orders (part 06): the numbers, the stage service for parts 07 and 08, the customer statistics (replacing the zeros of part 04), and the usage counters
        // that protect customers, products and door colours that orders use.
        services.AddScoped<IOrderNumbers, OrderNumbers>();
        services.AddScoped<QuoteLinePricer>();

        // Documents (part 13): every export builds one table and this turns it into the CSV or the Excel file.
        services.AddScoped<Rawaq.Application.Common.Export.ExportFileBuilder>();
        services.AddScoped<OrderStageService>();
        services.AddScoped<IOrderStageService>(sp => sp.GetRequiredService<OrderStageService>());
        services.AddScoped<ICustomerOrderStats, CustomerOrderStats>();
        services.AddScoped<IUsageCounter<Customer>, OrdersPerCustomerCounter>();
        services.AddScoped<IUsageCounter<Product>, OrderItemsPerProductCounter>();
        services.AddLookupUsageCounter<OrderColorUsageCounter>();

        // Contract projects (part 20): a project with orders is not deleted, a customer with projects is not deleted.
        services.AddScoped<IUsageCounter<Domain.Sales.ContractProject>, Features.Sales.Projects.Common.ProjectOrdersCounter>();
        services.AddScoped<IUsageCounter<Customer>, Features.Sales.Projects.Common.ProjectsPerCustomerCounter>();
        services.AddScoped<Features.Sales.Contractors.Common.ContractorPriceResolver>();

        // Inventory (part 07): the real stock reader replaces the placeholder of part 03, the ledger, the voucher issuer and the reorder suggester, and the usage counters that protect stock items,
        // stock categories and orders that vouchers use.
        services.AddScoped<StockLedger>();
        services.AddScoped<VoucherIssuer>();
        services.AddScoped<ReorderSuggester>();
        services.AddScoped<PoNumbers>();
        services.AddScoped<IUsageCounter<StockItem>, StockMovesUsageCounter>();
        services.AddScoped<IUsageCounter<StockItem>, VoucherLinesUsageCounter>();
        services.AddScoped<IUsageCounter<StockItem>, PoLinesUsageCounter>();
        services.AddScoped<IUsageCounter<StockItem>, BomLinesUsageCounter>();
        services.AddScoped<IUsageCounter<Order>, VouchersPerOrderCounter>();
        services.AddLookupUsageCounter<StockCategoryUsageCounter>();

        // Operations (part 08): the inspections and jobs of an order keep it from being deleted, the jobs of a team keep the team, and the inspection results keep the check items they used.
        services.AddScoped<IUsageCounter<Order>, InspectionsPerOrderCounter>();
        services.AddScoped<IUsageCounter<Order>, JobsPerOrderCounter>();
        services.AddScoped<IUsageCounter<Team>, JobsPerTeamCounter>();
        services.AddLookupUsageCounter<CheckItemResultsUsageCounter>();

        // Site surveys (part 21): the surveys of a customer or a team and the openings that suggest a product keep them from being deleted.
        services.AddScoped<IUsageCounter<Customer>, SurveysPerCustomerCounter>();
        services.AddScoped<IUsageCounter<Team>, SurveysPerTeamCounter>();
        services.AddScoped<IUsageCounter<Product>, SurveyOpeningsPerProductCounter>();

        // Assistant (part 11): the read-only tools (stateless, found by scan), the catalog that filters them by permission, and the answer loop.
        foreach (var tool in typeof(AssemblyReference).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && t.IsAssignableTo(typeof(IAssistantTool))))
        {
            services.AddSingleton(typeof(IAssistantTool), tool);
        }

        // Messaging (part 18): the notifier, the customer messenger, the cached templates, the access rule of messages, the built-in templates, the digest and its sections, and the daily tasks.
        services.AddScoped<INotifier, Notifier>();
        services.AddScoped<ICustomerMessenger, CustomerMessenger>();
        services.AddScoped<EmailBrandLoader>();
        services.AddScoped<TemplateStore>();
        services.AddScoped<MessageAccess>();
        services.AddScoped<MessageTransitions>();
        services.AddScoped<NotificationVisibility>();
        services.AddSingleton<IMessageTemplateSource, BuiltInTemplates>();
        services.AddScoped<DigestBuilder>();
        services.AddScoped<IDigestSection, OverdueDigestSection>();
        services.AddScoped<IDigestSection, CollectedYesterdayDigestSection>();
        services.AddScoped<IDigestSection, LowStockDigestSection>();
        services.AddScoped<IDigestSection, TodayJobsDigestSection>();
        services.AddScoped<IDigestSection, Features.Sales.Quotes.FollowUp.QuoteFollowUpDigestSection>();
        services.AddScoped<IDailyTask, DigestTask>();
        services.AddScoped<IDailyTask, NotificationsCleanupTask>();

        // Margin watch (part 23): the lines under the margin limit, the cost-change history and the staff alerts (immediate after a cost change, and the daily scan).
        services.AddScoped<MarginWatchLoader>();
        services.AddScoped<Features.Insights.TeamPerformance.Common.TeamPerformanceLoader>();
        services.AddScoped<MarginAlerts>();
        services.AddScoped<CostChangeRecorder>();
        services.AddScoped<IDailyTask, MarginWatchTask>();
        // Quote follow-up (part 22): the daily task, the reminder template, and the lost-reason lookup usage (a lost quote keeps its reason from being deleted).
        services.AddScoped<IDailyTask, Features.Sales.Quotes.FollowUp.QuoteFollowUpTask>();
        services.AddSingleton<IMessageTemplateSource, Features.Sales.Quotes.Common.QuoteTemplates>();
        services.AddLookupUsageCounter<QuoteLostReasonUsageCounter>();
        // After-sales (part 19): the door units issued when an order is installed (a stage observer), the ticket opener, the stats for part 24, the maintenance reminder and its template, and the usage counters
        // that keep an order, a product or a team with door units or tickets from being deleted.
        services.AddScoped<IOrderStageObserver, Features.Aftersales.DoorUnits.Common.DoorUnitIssuer>();
        services.AddScoped<Features.Aftersales.ServiceTickets.Common.ServiceTicketOpener>();
        services.AddScoped<Abstractions.Aftersales.IServiceTicketStats, Features.Aftersales.Stats.ServiceTicketStats>();
        // Part 24 reads the reviews of part 25 through IReviewStats; until part 25 registers its reader (AddScoped, which wins), no team has reviews.
        services.TryAddScoped<Abstractions.Aftersales.IReviewStats, Features.Aftersales.Stats.NoReviewStats>();
        services.AddSingleton<IMessageTemplateSource, Features.Aftersales.Maintenance.AftersalesTemplates>();
        services.AddScoped<IDailyTask, Features.Aftersales.Maintenance.MaintenanceReminderTask>();
        services.AddScoped<IUsageCounter<Order>, Features.Aftersales.DoorUnits.Common.DoorUnitsPerOrderCounter>();
        services.AddScoped<IUsageCounter<Order>, Features.Aftersales.ServiceTickets.Common.ServiceTicketsPerOrderCounter>();
        services.AddScoped<IUsageCounter<Team>, Features.Aftersales.DoorUnits.Common.DoorUnitsPerTeamCounter>();
        services.AddScoped<IUsageCounter<Team>, Features.Aftersales.ServiceTickets.Common.ServiceTicketsPerTeamCounter>();
        services.AddScoped<IUsageCounter<Product>, Features.Aftersales.DoorUnits.Common.DoorUnitsPerProductCounter>();
        // Reviews (part 25): the pending review prepared when an order is installed, the request message and its daily task, the real IReviewStats (AddScoped after the TryAdd above, so it wins) and the usage counters.
        services.AddScoped<IOrderStageObserver, Features.Aftersales.Reviews.Common.ReviewStageObserver>();
        services.AddScoped<Features.Aftersales.Reviews.Common.ReviewRequestor>();
        services.AddScoped<Abstractions.Aftersales.IReviewStats, Features.Aftersales.Stats.ReviewStats>();
        services.AddSingleton<IMessageTemplateSource, Features.Aftersales.Reviews.Common.ReviewTemplates>();
        services.AddScoped<IDailyTask, Features.Aftersales.Reviews.Common.ReviewRequestTask>();
        services.AddScoped<IUsageCounter<Order>, Features.Aftersales.Reviews.Common.ReviewsPerOrderCounter>();
        services.AddScoped<IUsageCounter<Team>, Features.Aftersales.Reviews.Common.ReviewsPerTeamCounter>();
        // Order tracking (part 27): the stage history and the ready/installed messages (a stage observer), the link message of a new order, the visit message of a booked job, and the templates.
        services.AddScoped<Features.Sales.Tracking.Common.TrackingMessenger>();
        services.AddScoped<IOrderStageObserver, Features.Sales.Tracking.Common.TrackingStageObserver>();
        services.AddScoped<IOrderCreatedObserver, Features.Sales.Tracking.Common.TrackingLinkSender>();
        services.AddScoped<Abstractions.Operations.IJobScheduleObserver, Features.Sales.Tracking.Common.TrackingJobNotifier>();
        services.AddSingleton<IMessageTemplateSource, Features.Sales.Tracking.Common.TrackingTemplates>();
        // Teams and calendar (part 16): the teams of a technician, for the technician app (part 17).
        services.AddScoped<Abstractions.Operations.ITechnicianTeams, Features.Operations.Teams.Common.TechnicianTeams>();
        services.AddScoped<Features.Operations.Jobs.Common.JobCardLoader>();

        // Files (part 15): the attachments contract (IAttachments) and the owner access, the public photo uploader, the customer signature check on a done job (IJobCompletionCheck of part 08),
        // the daily clean-up and the usage counters that keep an order, a customer or a contract project with live attachments from being deleted.
        services.AddScoped<Abstractions.Files.IAttachments, Features.Files.Common.AttachmentService>();
        services.AddScoped<Features.Files.Common.OwnerAccess>();
        services.AddScoped<Features.Files.Public.Common.PublicPhotoUploader>();
        services.AddScoped<Abstractions.Operations.IJobCompletionCheck, Features.Files.Common.SignatureCompletionCheck>();
        services.AddScoped<IDailyTask, Features.Files.Common.FilesCleanupTask>();
        services.AddScoped<IUsageCounter<Order>, Features.Files.Common.AttachmentsPerOrderCounter>();
        services.AddScoped<IUsageCounter<Customer>, Features.Files.Common.AttachmentsPerCustomerCounter>();
        services.AddScoped<IUsageCounter<Domain.Sales.ContractProject>, Features.Files.Common.AttachmentsPerProjectCounter>();

        services.AddSingleton<ToolCatalog>();
        services.AddScoped<IAssistantTurnRunner, AssistantTurnRunner>();

        // Global search (part 14): one ISearchSource per group (multiple registrations); later parts add their own groups the same way.
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.OrderSearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.QuoteSearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.CustomerSearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.SurveySearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.ProjectSearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.ServiceTicketSearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.DoorUnitSearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.ContactSearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.ProductSearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.StockItemSearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.PurchaseOrderSearchSource>();
        services.AddScoped<Abstractions.Search.ISearchSource, Features.Search.Global.Sources.VoucherSearchSource>();

        // Technician app (part 17): the scope of the signed-in technician (their teams), the idempotency keys, the readers of a job and a visit, the field notes and the daily key clean-up.
        services.AddScoped<Features.Operations.Tech.Common.TechScope>();
        services.AddScoped<Features.Operations.Tech.Common.TechKeys>();
        services.AddScoped<Features.Operations.Tech.Common.TechJobReader>();
        services.AddScoped<Features.Operations.Tech.Common.TechVisitReader>();
        services.AddScoped<Features.Operations.Tech.Common.FieldNoteWriter>();
        services.AddScoped<IDailyTask, Features.Operations.Tech.Common.TechRequestsCleanupTask>();

        return services;
    }
}
