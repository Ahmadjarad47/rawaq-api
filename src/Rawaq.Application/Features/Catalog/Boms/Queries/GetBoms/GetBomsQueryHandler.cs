using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Catalog.Boms.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Boms.Queries.GetBoms;

/// <summary>
/// The BOM list in at most three queries whatever the number of BOMs: the headers (with the line count), the material cost of every BOM (one SQL join and sum over the lines and the stock items) and,
/// with <c>include=lines</c>, the lines of all of them (one join). The SPA no longer reads the BOMs one by one.
/// </summary>
internal sealed class GetBomsQueryHandler(IApplicationDbContext db, BomCosting costing) : IQueryHandler<GetBomsQuery, IReadOnlyList<BomSummary>>
{
    public async ValueTask<Result<IReadOnlyList<BomSummary>>> Handle(GetBomsQuery query, CancellationToken cancellationToken)
    {
        var rows = await (
                from b in db.Boms.AsNoTracking()
                join p in db.Products.AsNoTracking() on b.Id equals p.Id
                orderby p.Type, p.Family, p.Price
                select new
                {
                    b.Id,
                    p.Name,
                    b.CuttingMin,
                    b.AssemblyMin,
                    b.FinishingMin,
                    b.PackingMin,
                    LineCount = db.Set<BomLine>().Count(l => l.ProductId == b.Id),
                    b.Version,
                })
            .ToListAsync(cancellationToken);

        var costs = await costing.MaterialCostsAsync(cancellationToken);
        var lines = query.IncludeLines && costing.Available
            ? await costing.LinesByProductAsync(cancellationToken)
            : new Dictionary<Guid, IReadOnlyList<BomLineResponse>>();

        IReadOnlyList<BomSummary> result =
        [
            .. rows.Select(r =>
            {
                var minutes = new ProcessMinutes(r.CuttingMin, r.AssemblyMin, r.FinishingMin, r.PackingMin);
                IReadOnlyList<BomLineResponse>? bomLines = query.IncludeLines ? lines.GetValueOrDefault(r.Id, []) : null;
                return new BomSummary(
                    r.Id, r.Name, r.LineCount, minutes, minutes.Total, costing.Available ? costs.GetValueOrDefault(r.Id) : null, costing.Available, r.Version, bomLines);
            }),
        ];
        return Result.Success(result);
    }
}
