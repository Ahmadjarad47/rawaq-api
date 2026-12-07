using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrders;

/// <summary>
/// A page of purchase orders, newest first (date, then number). <c>Status</c> is <c>draft</c>, <c>sent</c>, <c>received</c> or <c>cancelled</c>, <c>Supplier</c> matches the supplier exactly (ignoring
/// case), <c>Q</c> searches the number and the supplier. Cached 5 minutes under <c>purchase-orders</c>; the free-text <c>Q</c> is not cached.
/// </summary>
public sealed record GetPurchaseOrdersQuery(string? Status, string? Supplier, string? Q, int Page, int PageSize) : IQuery<PagedList<PoListItem>>
{
    public static readonly IReadOnlyList<string> Statuses = ["draft", "sent", "received", "cancelled"];
}
