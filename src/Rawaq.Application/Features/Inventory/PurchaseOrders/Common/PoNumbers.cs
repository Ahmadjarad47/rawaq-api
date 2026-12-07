using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Common;

/// <summary>The human number <c>PO-NNNN</c> over <see cref="INumberAllocator"/>: one counter that never resets. Must run inside the creating transaction.</summary>
internal sealed class PoNumbers(INumberAllocator allocator)
{
    public const string Scope = "purchase-order";

    public async Task<string> NextAsync(CancellationToken cancellationToken) =>
        PurchaseOrder.FormatNo(await allocator.NextAsync(Scope, 0, cancellationToken));
}
