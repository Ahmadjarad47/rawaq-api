namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>The keys of the transaction locks of the purchase orders: one per order (every command on it takes it, then the stock rows in id order) and one for applying suggestions.</summary>
internal static class PoLocks
{
    public const string Suggestions = "purchase-orders:suggestions";

    public static string For(Guid poId) => "purchase-order:" + poId;
}
