// The Like and ToLower calls are translated to SQL, not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Features.Inventory.StockItems.Common;
using Rawaq.Application.Features.Inventory.Vouchers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.Vouchers.Queries.GetVouchers;

internal sealed class GetVouchersQueryHandler(IApplicationDbContext db, ICacheService cache) : IQueryHandler<GetVouchersQuery, PagedList<VoucherListItem>>
{
    public async ValueTask<Result<PagedList<VoucherListItem>>> Handle(GetVouchersQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        if (SearchPattern.IsUsable(query.Q))
        {
            return await LoadAsync(query, request, cancellationToken);
        }

        var key = CacheKeys.For(
            "inventory",
            "vouchers:list",
            ("status", query.Status),
            ("order", query.OrderId),
            ("from", query.From),
            ("to", query.To),
            ("page", request.Page),
            ("size", request.Take));
        return await cache.GetOrSetAsync(key, token => LoadAsync(query, request, token), ["vouchers", "stock"], TimeSpan.FromMinutes(5), cancellationToken);
    }

    private async Task<PagedList<VoucherListItem>> LoadAsync(GetVouchersQuery query, PageRequest request, CancellationToken cancellationToken)
    {
        var vouchers = db.Vouchers.AsNoTracking();
        if (!string.IsNullOrEmpty(query.Status))
        {
            var status = Enum.GetValues<VoucherStatus>().Single(s => JsonNamingPolicy.KebabCaseLower.ConvertName(s.ToString()) == query.Status);
            vouchers = vouchers.Where(v => v.Status == status);
        }

        if (query.OrderId is { } orderId)
        {
            vouchers = vouchers.Where(v => v.OrderId == orderId);
        }

        if (query.From is { } from)
        {
            vouchers = vouchers.Where(v => v.VoucherDate >= from);
        }

        if (query.To is { } to)
        {
            vouchers = vouchers.Where(v => v.VoucherDate <= to);
        }

        if (SearchPattern.IsUsable(query.Q))
        {
            var pattern = SearchPattern.Contains(query.Q!.Trim().ToLowerInvariant());
            vouchers = vouchers.Where(v =>
                EF.Functions.Like(v.No.ToLower(), pattern, SearchPattern.EscapeCharacter)
                || db.Orders.Any(o => o.Id == v.OrderId && EF.Functions.Like(o.No.ToLower(), pattern, SearchPattern.EscapeCharacter)));
        }

        var total = await vouchers.CountAsync(cancellationToken);
        var page = await vouchers.OrderByDescending(v => v.VoucherDate).ThenByDescending(v => v.No).Skip(request.Skip).Take(request.Take).ToListAsync(cancellationToken);

        // Two small reads for the page: the order numbers, and the line totals at the current costs.
        var ids = page.Select(v => v.Id).ToList();
        var orderIds = page.Where(v => v.OrderId is not null).Select(v => v.OrderId!.Value).Distinct().ToList();
        var orderNos = await db.Orders.AsNoTracking().Where(o => orderIds.Contains(o.Id)).Select(o => new { o.Id, o.No }).ToDictionaryAsync(o => o.Id, o => o.No, cancellationToken);
        var lines = await (from l in db.Set<VoucherLine>().AsNoTracking()
                           where ids.Contains(l.VoucherId)
                           join i in db.StockItems.AsNoTracking() on l.ItemId equals i.Id
                           select new { l.VoucherId, l.Qty, i.Cost })
            .ToListAsync(cancellationToken);
        var totals = lines.GroupBy(l => l.VoucherId).ToDictionary(
            g => g.Key,
            g => (Count: g.Count(), Qty: g.Sum(l => l.Qty), Value: g.Sum(l => StockItemResponse.ValueOf(l.Qty, l.Cost))));

        var items = page.Select(v =>
        {
            var t = totals.GetValueOrDefault(v.Id);
            return new VoucherListItem(
                v.Id, v.No, v.OrderId, v.OrderId is { } o ? orderNos.GetValueOrDefault(o) : null, v.VoucherDate, v.Status, v.IssuedBy, t.Count, t.Qty, t.Value, v.Version);
        }).ToList();
        return new PagedList<VoucherListItem>(items, Math.Max(request.Page, 1), request.Take, total);
    }
}
