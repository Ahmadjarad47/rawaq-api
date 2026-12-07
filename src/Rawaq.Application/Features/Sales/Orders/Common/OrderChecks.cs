using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>The order rules that need the database: R3 (the customer) and R4 (the products and the colours).</summary>
internal static class OrderChecks
{
    /// <summary>
    /// R3: the customer exists, and a customer new to the order (a create, or a change of customer) is active. An old order keeps its customer even when
    /// that customer was switched off later (<paramref name="currentCustomerId"/> is the customer the order already has).
    /// </summary>
    public static async Task<Result> EnsureCustomerAsync(
        this IApplicationDbContext db, Guid customerId, Guid? currentCustomerId, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => new { c.Status })
            .FirstOrDefaultAsync(cancellationToken);
        if (customer is null)
        {
            return OrderErrors.CustomerNotFound;
        }

        return customer.Status != CustomerStatus.Active && currentCustomerId != customerId ? OrderErrors.CustomerInactive : Result.Success();
    }

    /// <summary>
    /// R4: every product exists; a line that is new (no id, or a different product than the stored line) needs an active product; a colour that is sent
    /// must be one the product comes in (checked for a new line or a changed colour, so an old line keeps a colour the product dropped later).
    /// </summary>
    public static async Task<Result> EnsureItemsAsync(
        this IApplicationDbContext db, IReadOnlyList<OrderItemDraft> items, IReadOnlyCollection<OrderItem>? existing, CancellationToken cancellationToken)
    {
        var ids = items.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Include(p => p.Colors).Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);

        foreach (var item in items)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
            {
                return OrderErrors.ProductNotFound;
            }

            var stored = item.Id is { } id ? existing?.FirstOrDefault(i => i.Id == id) : null;
            var isNew = stored is null || stored.ProductId != item.ProductId;
            if (isNew && !product.Active)
            {
                return OrderErrors.ProductInactive;
            }

            var color = string.IsNullOrWhiteSpace(item.Color) ? null : item.Color.Trim();
            if (color is not null && (isNew || stored!.Color != color) && !product.ColorCodes.Contains(color, StringComparer.Ordinal))
            {
                return OrderErrors.ColorNotOffered;
            }
        }

        return Result.Success();
    }
}
