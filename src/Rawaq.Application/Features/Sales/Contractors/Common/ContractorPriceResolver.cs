using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Contractors.Common;

/// <summary>
/// Loads the contractor pricing of a customer for some products (spec 20 R16): the price check uses it, and so can any part that prices a door for a known customer
/// (the site survey, part 21): <c>QuotePricing.ScaledUnitPrice(context.BasePrice(...).Price, ...)</c>, with no change to <see cref="QuotePricing"/>.
/// </summary>
public sealed class ContractorPriceResolver(IApplicationDbContext db)
{
    public async Task<ContractorPricingContext> LoadAsync(Guid customerId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        var discount = await db.ContractorTerms.AsNoTracking().Where(t => t.Id == customerId).Select(t => t.DiscountPercent).FirstOrDefaultAsync(cancellationToken);
        var fixedPrices = await db.Set<ContractorPrice>().AsNoTracking()
            .Where(p => p.CustomerId == customerId && productIds.Contains(p.ProductId))
            .ToDictionaryAsync(p => p.ProductId, p => p.UnitPrice, cancellationToken);
        return new ContractorPricingContext(discount, fixedPrices);
    }
}
