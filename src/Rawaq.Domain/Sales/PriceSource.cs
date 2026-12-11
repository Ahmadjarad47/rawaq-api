namespace Rawaq.Domain.Sales;

/// <summary>Where a contractor's base price came from (R16): a fixed price for the product, the general discount, or the catalogue price (JSON text: <c>fixed</c>, <c>discount</c>, <c>catalog</c>).</summary>
public enum PriceSource
{
    Catalog = 0,
    Discount = 1,
    Fixed = 2,
}
