using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Inventory.Vouchers.Common;

namespace Rawaq.Application.Features.Inventory.Vouchers.Queries.GetVouchers;

/// <summary>
/// A page of vouchers, newest first (date, then number). <c>Status</c> is <c>draft</c>, <c>issued</c> or <c>cancelled</c> (the tab), <c>OrderId</c> the vouchers of one order, <c>Q</c> the voucher or
/// order number, <c>From</c> and <c>To</c> the voucher date (inclusive). Cached 5 minutes under <c>vouchers</c> and <c>stock</c> (the value uses the item costs); the free-text <c>Q</c> is not cached.
/// </summary>
public sealed record GetVouchersQuery(string? Status, Guid? OrderId, string? Q, DateOnly? From, DateOnly? To, int Page, int PageSize) : IQuery<PagedList<VoucherListItem>>
{
    public static readonly IReadOnlyList<string> Statuses = ["draft", "issued", "cancelled"];
}
