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
using Rawaq.Application.Features.Catalog.Products.Common;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Crm;
using Rawaq.Application.Features.MasterData.Lookups.Common;
using Rawaq.Application.Features.MasterData.Public.Common;
using Rawaq.Application.Features.Identity.Sessions.Common;
using Rawaq.Application.Features.Identity.Users.Common;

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

        // Master data (part 02): the cached reader and the usage counters that guard lookup deletes. Later parts add their own counters.
        services.AddScoped<IMasterDataReader, MasterDataReader>();
        services.AddLookupUsageCounter<CheckItemUsageCounter>();
        services.AddLookupUsageCounter<SiteProjectUsageCounter>();

        // Catalog (part 03): products count as users of door types, families and colours; the stock reader is replaced by part 07.
        services.AddLookupUsageCounter<ProductUsageCounter>();
        services.TryAddSingleton<IStockItemReader, UnavailableStockItemReader>();
        services.AddScoped<BomCosting>();

        // CRM (part 04): customers count as users of customer types; the order statistics are the orders part (06) below.
        services.AddLookupUsageCounter<CustomerTypeUsageCounter>();
        services.AddScoped<ICustomerPhoneMatcher, CustomerPhoneMatcher>();

        // Orders (part 06): the numbers, the stage service for parts 07 and 08, the customer statistics (replacing the zeros of part 04), and the usage counters
        // that protect customers, products and door colours that orders use.
        services.AddScoped<IOrderNumbers, OrderNumbers>();
        services.AddScoped<OrderStageService>();
        services.AddScoped<IOrderStageService>(sp => sp.GetRequiredService<OrderStageService>());
        services.AddScoped<ICustomerOrderStats, CustomerOrderStats>();
        services.AddScoped<IUsageCounter<Customer>, OrdersPerCustomerCounter>();
        services.AddScoped<IUsageCounter<Product>, OrderItemsPerProductCounter>();
        services.AddLookupUsageCounter<OrderColorUsageCounter>();

        return services;
    }
}
