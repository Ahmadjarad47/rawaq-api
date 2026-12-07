using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.Vouchers.Common;

namespace Rawaq.Application.Features.Inventory.Vouchers.Queries.GetVoucherById;

/// <summary>One voucher with its lines (ETag, 404 when missing); feeds the print sheet. Cached 5 minutes under <c>vouchers:{id}</c> and <c>stock</c> (the line costs).</summary>
public sealed record GetVoucherByIdQuery(Guid Id) : ICachedQuery<VoucherResponse>
{
    public string CacheKey => CacheKeys.For("inventory", "vouchers", ("id", Id));

    public IReadOnlyCollection<string> Tags => [$"vouchers:{Id}", "stock"];

    public TimeSpan? Duration => null;
}
