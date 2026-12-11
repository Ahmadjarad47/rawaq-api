namespace Rawaq.Domain.Sales;

/// <summary>A fixed door price of a contractor for one product (<c>sales.contractor_prices</c>, keyed by customer and product): the price of the product at its default size.</summary>
public sealed class ContractorPrice
{
    public const decimal MaxUnitPrice = 99_999.999m;
    public const int MaxLines = 500;

    private ContractorPrice()
    {
    }

    public ContractorPrice(Guid customerId, Guid productId, decimal unitPrice, DateTimeOffset at, Guid? by)
    {
        CustomerId = customerId;
        ProductId = productId;
        UnitPrice = unitPrice;
        UpdatedAt = at;
        UpdatedBy = by;
    }

    public Guid CustomerId { get; private set; }

    public Guid ProductId { get; private set; }

    public decimal UnitPrice { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    /// <summary>R20: a price is above zero, up to <see cref="MaxUnitPrice"/>, with three decimals at most.</summary>
    public static bool IsValidPrice(decimal price) => price is > 0 and <= MaxUnitPrice && decimal.Round(price, 3) == price;
}
