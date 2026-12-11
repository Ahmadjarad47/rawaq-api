using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>One purchase order with its lines, and the answer of every write. <c>Total</c> is the stored sum of the lines; <c>Version</c> is the ETag; <c>CostChanged</c> (part 23) is true when the receipt changed the cost of an item.</summary>
public sealed record PoResponse(
    Guid Id,
    string No,
    string Supplier,
    DateOnly Date,
    DateOnly ExpectedDate,
    PurchaseOrderStatus Status,
    string? Notes,
    decimal Total,
    IReadOnlyList<PoLineResponse> Lines,
    DateTimeOffset? SentAt,
    DateTimeOffset? ReceivedAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset CreatedAt,
    uint Version,
    bool CostChanged = false);
