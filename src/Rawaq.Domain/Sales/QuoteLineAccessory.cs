namespace Rawaq.Domain.Sales;

/// <summary>One accessory of a quote line (<c>sales.quote_line_accessories</c>): a snapshot of its code, names and price when the quote was made.</summary>
public sealed class QuoteLineAccessory
{
    internal QuoteLineAccessory(Guid quoteLineId, string code, string name, string nameEn, decimal price)
    {
        QuoteLineId = quoteLineId;
        Code = code;
        Name = name;
        NameEn = nameEn;
        Price = price;
    }

    private QuoteLineAccessory()
    {
    }

    public Guid QuoteLineId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public decimal Price { get; private set; }
}
