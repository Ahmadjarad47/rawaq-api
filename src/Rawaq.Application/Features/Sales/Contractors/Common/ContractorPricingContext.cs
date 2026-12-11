using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Contractors.Common;

/// <summary>What decides the price of a contractor's door (spec 20 R16): the general discount and the fixed prices of the products asked for. Prices a product through <see cref="ContractorPricing"/>.</summary>
public sealed record ContractorPricingContext(decimal DiscountPercent, IReadOnlyDictionary<Guid, decimal> FixedPrices)
{
    /// <summary>A customer with no terms and no fixed prices: every product is at its catalogue price.</summary>
    public static readonly ContractorPricingContext None = new(0m, new Dictionary<Guid, decimal>());

    public (decimal Price, PriceSource Source) BasePrice(Guid productId, decimal catalogPrice) =>
        ContractorPricing.BasePrice(FixedPrices.TryGetValue(productId, out var fixedPrice) ? fixedPrice : null, DiscountPercent, catalogPrice);
}
