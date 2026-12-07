using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Api.Endpoints.Inventory.PurchaseOrders.Common;

/// <summary>The body of a create and an edit of a purchase order: the supplier (free text, may be empty until sent), the order date, the expected date, notes and the lines (<c>itemId</c>, <c>qty</c>, <c>unitCost</c>).</summary>
public sealed record PurchaseOrderRequest(string? Supplier, DateOnly? Date, DateOnly? ExpectedDate, string? Notes, IReadOnlyList<PoLineInput>? Lines);
