namespace Rawaq.Domain.Inventory;

/// <summary>A line of a purchase order (<c>inventory.po_lines</c>): the item, the quantity and the cost of one unit. Change it only through the order.</summary>
public sealed class PoLine
{
    internal PoLine(Guid poId, int lineNo, PoLineDraft d)
    {
        PoId = poId;
        ItemId = d.ItemId;
        Set(lineNo, d);
    }

    private PoLine()
    {
    }

    public Guid PoId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Qty { get; private set; }

    public decimal UnitCost { get; private set; }

    /// <summary>The position in the list, from 1.</summary>
    public short LineNo { get; private set; }

    /// <summary><c>qty x unit cost</c>, three decimals.</summary>
    public decimal LineTotal => decimal.Round(Qty * UnitCost, 3, MidpointRounding.AwayFromZero);

    internal void Set(int lineNo, PoLineDraft d)
    {
        LineNo = (short)lineNo;
        Qty = d.Qty;
        UnitCost = d.UnitCost;
    }
}
