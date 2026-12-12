using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Jobs.Queries.GetJobs;

internal sealed class GetJobsQueryHandler(IApplicationDbContext db, ICacheService cache, IClock clock) : IQueryHandler<GetJobsQuery, IReadOnlyList<JobResponse>>
{
    public async ValueTask<Result<IReadOnlyList<JobResponse>>> Handle(GetJobsQuery query, CancellationToken cancellationToken)
    {
        // The period: a week starts on Sunday and ends on Saturday; none given means the current week.
        var (from, to) = query.Week is { } week
            ? (JobRules.WeekStart(week), JobRules.WeekStart(week).AddDays(6))
            : query is { From: { } f, To: { } t } ? (f, t) : (JobRules.WeekStart(clock.Today), JobRules.WeekStart(clock.Today).AddDays(6));

        var key = CacheKeys.For("operations", "jobs:list", ("from", from), ("to", to), ("team", query.TeamId), ("status", query.Status), ("order", query.OrderId));
        return Result.Success(await cache.GetOrSetAsync(key, token => LoadAsync(query, from, to, token), ["jobs", "orders", "customers"], TimeSpan.FromMinutes(5), cancellationToken));
    }

    private async Task<IReadOnlyList<JobResponse>> LoadAsync(GetJobsQuery query, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var jobs = db.Jobs.AsNoTracking().Where(j => j.JobDate >= from && j.JobDate <= to);
        if (query.TeamId is { } teamId)
        {
            jobs = jobs.Where(j => j.TeamId == teamId);
        }

        if (query.OrderId is { } orderId)
        {
            jobs = jobs.Where(j => j.OrderId == orderId);
        }

        if (!string.IsNullOrEmpty(query.Status))
        {
            var status = Enum.GetValues<JobStatus>().Single(s => JobStatusText(s) == query.Status);
            jobs = jobs.Where(j => j.Status == status);
        }

        return await (from j in jobs
                      join o in db.Orders.AsNoTracking() on j.OrderId equals o.Id
                      join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                      orderby j.JobDate, j.Window, j.Id
                      select new JobResponse(j.Id, j.OrderId, o.No, c.Name, j.Kind, j.TeamId, j.JobDate, j.Window, j.Status, j.Address, j.Notes, j.CompletedAt, j.FirstJobDate, j.RescheduleCount, j.FailCount, j.Version))
            .ToListAsync(cancellationToken);
    }

    private static string JobStatusText(JobStatus status) => System.Text.Json.JsonNamingPolicy.KebabCaseLower.ConvertName(status.ToString());
}
