using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>R1 over <see cref="INumberAllocator"/>: one counter per year of the order date.</summary>
internal sealed class OrderNumbers(INumberAllocator allocator) : IOrderNumbers
{
    public const string Scope = "order";

    public async Task<string> NextAsync(DateOnly orderDate, CancellationToken cancellationToken) =>
        Order.FormatNo(orderDate.Year, await allocator.NextAsync(Scope, (short)orderDate.Year, cancellationToken));
}
