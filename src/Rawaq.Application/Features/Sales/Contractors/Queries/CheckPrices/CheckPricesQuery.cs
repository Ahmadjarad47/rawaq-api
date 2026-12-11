using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Contractors.Common;

namespace Rawaq.Application.Features.Sales.Contractors.Queries.CheckPrices;

/// <summary>
/// Spec 20 R16: the price of up to 100 door lines for a customer, as the server decides it (a fixed price, else the general discount, else the catalogue price, then the size
/// factor of <c>QuotePricing</c>). Read only, never cached; the order form uses it to suggest the unit price.
/// </summary>
public sealed record CheckPricesQuery(Guid CustomerId, IReadOnlyList<PriceCheckLineInput>? Lines) : IQuery<PriceCheckResponse>;
