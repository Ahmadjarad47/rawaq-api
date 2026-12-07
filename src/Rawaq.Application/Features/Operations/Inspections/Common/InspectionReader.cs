using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Inspections.Common;

/// <summary>
/// Reads inspections as the API shows them (the detail, the answer of the record command and the list with <c>include=results</c>): the root with its order number and customer, the results in order and their
/// labels from the master data (the labels of stopped items too). Small indexed reads, no tracking, so it also sees what the caller just saved in the same transaction.
/// </summary>
internal static class InspectionReader
{
    public static async Task<InspectionResponse?> LoadAsync(IApplicationDbContext db, IMasterDataReader masterData, Guid id, CancellationToken cancellationToken)
    {
        var root = await (from i in db.Inspections.AsNoTracking()
                          where i.Id == id
                          join o in db.Orders.AsNoTracking() on i.OrderId equals o.Id
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                          select new { Inspection = i, OrderNo = o.No, CustomerName = c.Name }).FirstOrDefaultAsync(cancellationToken);
        if (root is null)
        {
            return null;
        }

        var results = (await ResultsAsync(db, masterData, [id], cancellationToken)).GetValueOrDefault(id, []);
        var insp = root.Inspection;
        return new InspectionResponse(
            insp.Id, insp.OrderId, root.OrderNo, root.CustomerName, insp.InspectionDate, insp.Inspector, insp.Outcome, insp.DefectsCount, insp.StageBefore, insp.StageAfter, insp.Notes, results, insp.CreatedAt, insp.Version);
    }

    /// <summary>The results of the given inspections, in recorded order, with their labels: one query for all of them (the labels come from the cached master data).</summary>
    public static async Task<Dictionary<Guid, IReadOnlyList<InspectionResultResponse>>> ResultsAsync(
        IApplicationDbContext db, IMasterDataReader masterData, IReadOnlyCollection<Guid> inspectionIds, CancellationToken cancellationToken)
    {
        var rows = await db.Set<InspectionResult>().AsNoTracking()
            .Where(r => inspectionIds.Contains(r.InspectionId))
            .OrderBy(r => r.InspectionId).ThenBy(r => r.Position)
            .ToListAsync(cancellationToken);
        var labels = (await masterData.GetLookupsAsync(LookupKinds.CheckItem, cancellationToken)).ToDictionary(l => l.Code);
        return rows.GroupBy(r => r.InspectionId).ToDictionary(
            g => g.Key,
            g => (IReadOnlyList<InspectionResultResponse>)[.. g.Select(r =>
            {
                labels.TryGetValue(r.ItemCode, out var label);
                return new InspectionResultResponse(r.ItemCode, label?.Ar ?? r.ItemCode, label?.En ?? r.ItemCode, label?.Category, r.Pass, r.Note);
            })]);
    }
}
