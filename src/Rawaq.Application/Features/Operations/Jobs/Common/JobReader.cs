using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;

namespace Rawaq.Application.Features.Operations.Jobs.Common;

/// <summary>Reads jobs as the API shows them: each with its order number and customer name in one join, no tracking, so it also sees what the caller just saved in the same transaction.</summary>
internal static class JobReader
{
    public static IQueryable<JobResponse> Query(IApplicationDbContext db) =>
        from j in db.Jobs.AsNoTracking()
        join o in db.Orders.AsNoTracking() on j.OrderId equals o.Id
        join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
        select new JobResponse(j.Id, j.OrderId, o.No, c.Name, j.Kind, j.TeamId, j.JobDate, j.Window, j.Status, j.Address, j.Notes, j.CompletedAt, j.Version);

    public static Task<JobResponse?> LoadAsync(IApplicationDbContext db, Guid id, CancellationToken cancellationToken) =>
        Query(db).Where(j => j.Id == id).FirstOrDefaultAsync(cancellationToken);
}
