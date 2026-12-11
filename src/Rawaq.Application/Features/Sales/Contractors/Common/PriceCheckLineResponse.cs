using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Contractors.Common;

/// <summary>
/// The price of one line for the contractor: the <c>BasePrice</c> at the product's default size and where it came from (<c>PriceSource</c>), the <c>UnitPrice</c> at the
/// asked size (<c>QuotePricing.ScaledUnitPrice</c>), the accessories per door (never discounted) and the line total.
/// </summary>
public sealed record PriceCheckLineResponse(Guid ProductId, decimal BasePrice, PriceSource PriceSource, decimal UnitPrice, decimal AccessoriesPerDoor, decimal LineTotal);
