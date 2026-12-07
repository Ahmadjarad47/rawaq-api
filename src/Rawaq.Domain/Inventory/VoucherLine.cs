namespace Rawaq.Domain.Inventory;

/// <summary>A line of a voucher (<c>inventory.voucher_lines</c>): a stock item and a quantity above zero. The lines of a voucher are merged by item (R9). Change it only through the voucher.</summary>
public sealed class VoucherLine
{
    internal VoucherLine(Guid voucherId, int lineNo, Guid itemId, decimal qty)
    {
        VoucherId = voucherId;
        LineNo = (short)lineNo;
        ItemId = itemId;
        Qty = qty;
    }

    internal void Set(int lineNo, decimal qty)
    {
        LineNo = (short)lineNo;
        Qty = qty;
    }

    private VoucherLine()
    {
    }

    public Guid VoucherId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Qty { get; private set; }

    /// <summary>The position in the list, from 1.</summary>
    public short LineNo { get; private set; }
}
