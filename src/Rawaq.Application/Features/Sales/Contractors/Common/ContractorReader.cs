using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Contractors.Common;

/// <summary>Reads the price list of a customer as the API shows it: the terms and the fixed prices with the product names and the catalogue prices.</summary>
internal static class ContractorReader
{
    public static async Task<ContractorResponse> LoadAsync(IApplicationDbContext db, Guid customerId, CancellationToken cancellationToken)
    {
        var terms = await db.ContractorTerms.AsNoTracking()
            .Where(t => t.Id == customerId)
            .Select(t => new ContractorTermsResponse(t.DiscountPercent, t.DefaultRetentionPercent, t.PaymentTermsDays, t.Notes, t.Version))
            .FirstOrDefaultAsync(cancellationToken);
        var prices = await (from price in db.Set<ContractorPrice>().AsNoTracking()
                            where price.CustomerId == customerId
                            join p in db.Products.AsNoTracking() on price.ProductId equals p.Id
                            orderby p.Name
                            select new ContractorPriceRow(p.Id, p.Name, p.NameEn, p.Width, p.Height, p.Price, price.UnitPrice))
            .ToListAsync(cancellationToken);
        return new ContractorResponse(terms, prices);
    }
}
