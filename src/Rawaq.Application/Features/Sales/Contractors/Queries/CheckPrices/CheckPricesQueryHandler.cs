using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Contractors.Common;
using Rawaq.Application.Features.Sales.Quotes.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Contractors.Queries.CheckPrices;

internal sealed class CheckPricesQueryHandler(IApplicationDbContext db, IMasterDataReader master, ContractorPriceResolver resolver)
    : IQueryHandler<CheckPricesQuery, PriceCheckResponse>
{
    private const string GlassShape = "glass";

    public async ValueTask<Result<PriceCheckResponse>> Handle(CheckPricesQuery query, CancellationToken cancellationToken)
    {
        var inputs = query.Lines ?? [];
        if (inputs.Count is < 1 or > 100)
        {
            return ContractorErrors.LinesInvalid;
        }

        if (!await db.Customers.AnyAsync(c => c.Id == query.CustomerId, cancellationToken))
        {
            return CustomerErrors.NotFound;
        }

        var ids = inputs.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken);
        var pricing = await resolver.LoadAsync(query.CustomerId, ids, cancellationToken);
        var accessories = (await master.GetLookupsAsync(LookupKinds.Accessory, cancellationToken)).Where(a => a.Active).ToList();
        var families = (await master.GetLookupsAsync(LookupKinds.DoorFamily, cancellationToken)).ToDictionary(f => f.Code, f => f.Shape, StringComparer.Ordinal);

        var lines = new List<PriceCheckLineResponse>(inputs.Count);
        foreach (var input in inputs)
        {
            if (!products.TryGetValue(input.ProductId, out var product) || !product.Active)
            {
                return ContractorErrors.ProductUnavailable;
            }

            var chosen = QuoteAccessories.ForLine(accessories, families.GetValueOrDefault(product.Family) == GlassShape, input.AccessoryIds);
            if (chosen is null)
            {
                return ContractorErrors.AccessoryNotAllowed;
            }

            var (basePrice, source) = pricing.BasePrice(product.Id, product.Price);
            var unit = QuotePricing.ScaledUnitPrice(basePrice, input.Width, input.Height, product.Width, product.Height);
            var perDoor = chosen.Sum(a => a.Price ?? 0m);
            lines.Add(new PriceCheckLineResponse(product.Id, basePrice, source, unit, perDoor, QuotePricing.LineTotal(unit, perDoor, input.Qty)));
        }

        return new PriceCheckResponse(lines, lines.Sum(l => l.LineTotal));
    }
}
