using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Messaging.DailyTasks.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Messaging.DailyTasks.Queries.GetDailyTasks;

internal sealed class GetDailyTasksQueryHandler(IApplicationDbContext db, IDailyTaskRunner runner, IClock clock) : IQueryHandler<GetDailyTasksQuery, DailyTasksResponse>
{
    private static readonly TimeSpan Kuwait = TimeSpan.FromHours(3);

    public async ValueTask<Result<DailyTasksResponse>> Handle(GetDailyTasksQuery query, CancellationToken cancellationToken)
    {
        var hour = await db.AppSettings.AsNoTracking().Select(s => (int)s.DailyTasksHour).FirstAsync(cancellationToken);
        var since = clock.Today.AddDays(-30);
        var runs = await db.DailyJobRuns.AsNoTracking().Where(r => r.Day >= since).OrderByDescending(r => r.Day).ToListAsync(cancellationToken);
        var tasks = runner.Tasks.Select(t => new DailyTaskItem(
            t.Code,
            t.Name,
            [.. runs.Where(r => r.TaskCode == t.Code).Take(7).Select(r => new DailyTaskRunItem(r.Day, r.Status, r.Attempt, r.StartedAt, r.FinishedAt, r.Summary, r.Error))])).ToList();

        var local = clock.UtcNow.UtcDateTime + Kuwait;
        var next = local.Date.AddHours(hour);
        if (local >= next)
        {
            next = next.AddDays(1);
        }

        return new DailyTasksResponse(hour, new DateTimeOffset(DateTime.SpecifyKind(next, DateTimeKind.Unspecified), Kuwait).ToUniversalTime(), tasks);
    }
}
