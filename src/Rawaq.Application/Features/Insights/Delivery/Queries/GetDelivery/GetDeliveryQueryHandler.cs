using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Delivery.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.Delivery.Queries.GetDelivery;

/// <summary>Four counters in one statement, each on its own index (<c>ix_jobs_date</c> for the day and the week, <c>ix_jobs_open</c> for the open ones). <c>{0}</c> is the day, <c>{1}</c> the Sunday of its week, <c>{2}</c> the next Sunday.</summary>
internal sealed class GetDeliveryQueryHandler(IRawSql sql) : IQueryHandler<GetDeliveryQuery, DeliveryResponse>
{
    private const string Statement = """
        SELECT (SELECT count(*) FROM operations.jobs WHERE job_date = {0}::date) AS today,
               (SELECT count(*) FROM operations.jobs WHERE job_date >= {1}::date AND job_date < {2}::date) AS week,
               (SELECT count(*) FROM operations.jobs WHERE status = 'failed') AS failed,
               (SELECT count(*) FROM operations.jobs WHERE status IN ('planned', 'on-the-way')) AS open
        """;

    public async ValueTask<Result<DeliveryResponse>> Handle(GetDeliveryQuery query, CancellationToken cancellationToken)
    {
        var weekStart = query.Date.AddDays(-(int)query.Date.DayOfWeek);
        var row = (await sql.QueryAsync<DeliveryRow>(Statement, [query.Date, weekStart, weekStart.AddDays(7)], cancellationToken)).Single();
        return new DeliveryResponse((int)row.Today, (int)row.Week, (int)row.Failed, (int)row.Open, weekStart);
    }
}
