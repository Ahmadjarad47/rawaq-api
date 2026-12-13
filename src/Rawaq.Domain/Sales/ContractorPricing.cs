namespace Rawaq.Domain.Sales;

/// <summary>
/// The one rule for a contractor's door price (spec 20 R16): a fixed price for the product wins, then the general discount on the catalogue price, then the
/// catalogue price. The base price then goes through <see cref="QuotePricing.ScaledUnitPrice"/> unchanged, so the size factor and the rounding stay in one place.
/// Accessories are never discounted (the same as spec 05 R8).
/// </summary>
public static class ContractorPricing
{
    public static (decimal Price, PriceSource Source) BasePrice(decimal? fixedPrice, decimal discountPercent, decimal catalogPrice)
    {
        if (fixedPrice is { } fixedValue)
        {
            return (fixedValue, PriceSource.Fixed);
        }

        return discountPercent > 0
            ? (decimal.Round(catalogPrice * (1 - discountPercent / 100m), 3, MidpointRounding.AwayFromZero), PriceSource.Discount)
            : (catalogPrice, PriceSource.Catalog);
    }
}
