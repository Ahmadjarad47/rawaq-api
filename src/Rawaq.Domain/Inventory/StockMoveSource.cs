namespace Rawaq.Domain.Inventory;

/// <summary>What posted a ledger move (kebab-case text): a person (<c>manual</c>), the opening balance of a new item, a voucher issue or its cancellation, a purchase order receipt.</summary>
public enum StockMoveSource
{
    Manual = 0,
    Opening = 1,
    VoucherIssue = 2,
    VoucherCancel = 3,
    PoReceive = 4,
}
