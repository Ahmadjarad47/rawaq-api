namespace Rawaq.Domain.Sales;

/// <summary>
/// A quote line (<c>sales.quote_lines</c>): an immutable snapshot (R17). The product and the codes have no foreign keys, so a change or delete
/// in the catalog never touches a quote.
/// </summary>
public sealed class QuoteLine
{
    private readonly List<QuoteLineAccessory> _accessories = [];

    internal QuoteLine(Guid quoteId, int lineNo, QuoteLineDraft d)
    {
        Id = Guid.CreateVersion7();
        QuoteId = quoteId;
        LineNo = (short)lineNo;
        ProductId = d.ProductId;
        ProductName = d.ProductName;
        ProductNameEn = d.ProductNameEn;
        DoorType = d.DoorType;
        Family = d.Family;
        Color = d.Color;
        Width = (short)d.Width;
        Height = (short)d.Height;
        Qty = d.Qty;
        UnitPrice = d.UnitPrice;
        AccessoriesPerDoor = d.Accessories.Sum(a => a.Price);
        LineTotal = QuotePricing.LineTotal(UnitPrice, AccessoriesPerDoor, Qty);
        _accessories.AddRange(d.Accessories.Select(a => new QuoteLineAccessory(Id, a.Code, a.Name, a.NameEn, a.Price)));
    }

    private QuoteLine()
    {
    }

    public Guid Id { get; private set; }

    public Guid QuoteId { get; private set; }

    public short LineNo { get; private set; }

    public Guid ProductId { get; private set; }

    public string ProductName { get; private set; } = string.Empty;

    public string ProductNameEn { get; private set; } = string.Empty;

    public string DoorType { get; private set; } = string.Empty;

    public string Family { get; private set; } = string.Empty;

    public string Color { get; private set; } = string.Empty;

    public short Width { get; private set; }

    public short Height { get; private set; }

    public int Qty { get; private set; }

    /// <summary>The door price after the size factor.</summary>
    public decimal UnitPrice { get; private set; }

    public decimal AccessoriesPerDoor { get; private set; }

    public decimal LineTotal { get; private set; }

    public IReadOnlyCollection<QuoteLineAccessory> Accessories => _accessories;
}
