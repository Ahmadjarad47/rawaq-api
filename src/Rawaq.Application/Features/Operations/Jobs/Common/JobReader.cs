using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;

namespace Rawaq.Application.Features.Operations.Jobs.Common;

/// <summary>Reads a job as the API shows it: with its order number and customer name in one join, no tracking, so it also sees what the caller just saved in the same transaction.</summary>
internal static class JobReader
{
    public static async Task<JobResponse?> LoadAsync(IApplicationDbContext db, Guid id, CancellationToken cancellationToken) =>
        await (from j in db.Jobs.AsNoTracking()
               where j.Id == id
               join o in db.Orders.AsNoTracking() on j.OrderId equals o.Id
               join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
               select new JobResponse(j.Id, j.OrderId, o.No, c.Name, j.Kind, j.TeamId, j.JobDate, j.Window, j.Status, j.Address, j.Notes, j.CompletedAt, j.FirstJobDate, j.RescheduleCount, j.FailCount, j.Version))
            .FirstOrDefaultAsync(cancellationToken);
}
