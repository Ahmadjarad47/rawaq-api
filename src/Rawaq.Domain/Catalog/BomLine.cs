namespace Rawaq.Domain.Catalog;

/// <summary>One material of a bill of materials (<c>catalog.bom_lines</c>). A child row: change it through <see cref="Bom.ReplaceLines"/>.</summary>
public sealed class BomLine
{
    internal BomLine(Guid productId, int lineNo, Guid stockItemId, decimal qtyPerDoor, decimal wastePct)
    {
        ProductId = productId;
        LineNo = lineNo;
        StockItemId = stockItemId;
        QtyPerDoor = qtyPerDoor;
        WastePct = wastePct;
    }

    private BomLine()
    {
    }

    public Guid ProductId { get; private set; }

    /// <summary>The position in the list, from 1.</summary>
    public int LineNo { get; private set; }

    public Guid StockItemId { get; private set; }

    public decimal QtyPerDoor { get; private set; }

    public decimal WastePct { get; private set; }

    /// <summary>Quantity including waste: qty x (1 + waste / 100), to four decimals (half away from zero, as PostgreSQL rounds).</summary>
    public decimal QtyWithWaste => decimal.Round(QtyPerDoor * (1 + WastePct / 100m), 4, MidpointRounding.AwayFromZero);
}
