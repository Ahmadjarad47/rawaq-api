using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Inspections.Common;

/// <summary>
/// Reads one inspection as the API shows it (the detail and the answer of the record command): the root with its order number and customer, the results in order and their labels from the master data
/// (the labels of stopped items too). Small indexed reads, no tracking, so it also sees what the caller just saved in the same transaction.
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

        var rows = await db.Set<InspectionResult>().AsNoTracking().Where(r => r.InspectionId == id).OrderBy(r => r.Position).ToListAsync(cancellationToken);
        var labels = (await masterData.GetLookupsAsync(LookupKinds.CheckItem, cancellationToken)).ToDictionary(l => l.Code);
        var results = rows.Select(r =>
        {
            labels.TryGetValue(r.ItemCode, out var label);
            return new InspectionResultResponse(r.ItemCode, label?.Ar ?? r.ItemCode, label?.En ?? r.ItemCode, label?.Category, r.Pass, r.Note);
        }).ToList();

        var insp = root.Inspection;
        return new InspectionResponse(
            insp.Id, insp.OrderId, root.OrderNo, root.CustomerName, insp.InspectionDate, insp.Inspector, insp.Outcome, insp.DefectsCount, insp.StageBefore, insp.StageAfter, insp.Notes, results, insp.CreatedAt, insp.Version);
    }
}
