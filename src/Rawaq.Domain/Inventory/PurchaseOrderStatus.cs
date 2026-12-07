namespace Rawaq.Domain.Inventory;

/// <summary>Purchase order state (kebab-case text). Only draft to sent, draft to cancelled, sent to received and sent to cancelled are allowed (R14).</summary>
public enum PurchaseOrderStatus
{
    Draft = 0,
    Sent = 1,
    Received = 2,
    Cancelled = 3,
}
