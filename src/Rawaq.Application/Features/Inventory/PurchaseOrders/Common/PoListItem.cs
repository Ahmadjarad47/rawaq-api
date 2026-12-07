using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>A purchase order row of the list.</summary>
public sealed record PoListItem(
    Guid Id,
    string No,
    string Supplier,
    DateOnly Date,
    DateOnly ExpectedDate,
    PurchaseOrderStatus Status,
    decimal Total,
    int LineCount,
    uint Version);
