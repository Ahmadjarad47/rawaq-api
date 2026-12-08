using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Common;
using Rawaq.Application.Features.Insights.Sales.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.Sales.Queries.GetSales;

/// <summary>Two statements: the totals and the grouped rows (each one <c>GROUP BY</c>).</summary>
internal sealed class GetSalesQueryHandler(IRawSql sql) : IQueryHandler<GetSalesQuery, SalesResponse>
{
    public async ValueTask<Result<SalesResponse>> Handle(GetSalesQuery query, CancellationToken cancellationToken)
    {
        if (!DateRanges.IsValid(query.From, query.To))
        {
            return InsightsErrors.InvalidRange;
        }

        var group = query.Group;
        if (!SalesGroups.IsKnown(group))
        {
            return InsightsErrors.InvalidGroupBy;
        }

        if (group == SalesGroups.Day && query.To.DayNumber - query.From.DayNumber >= SalesGroups.MaxDailyDays)
        {
            return InsightsErrors.DailyRangeTooLong;
        }

        var totals = (await sql.QueryAsync<SalesTotalsRow>(SalesSql.Totals, [query.From, query.To], cancellationToken)).Single();
        var rows = SalesGroups.IsTime(group)
            ? await sql.QueryAsync<SalesRow>(SalesSql.ByTime(group), [query.From, query.To, SalesGroups.BucketStart(group, query.From)], cancellationToken)
            : await sql.QueryAsync<SalesRow>(
                group switch
                {
                    SalesGroups.DoorType => SalesSql.ByDoorType,
                    SalesGroups.Product => SalesSql.ByProduct,
                    _ => SalesSql.ByCustomer,
                },
                [query.From, query.To, query.RowLimit],
                cancellationToken);

        return new SalesResponse(
            query.From,
            query.To,
            group,
            new SalesTotalsResponse(Money.Round(totals.Sales), Money.Round(totals.Collected), totals.Orders, totals.Doors),
            [.. rows.Select(r => new SalesRowResponse(r.Key, r.Label, Money.Round(r.Sales), r.Collected is { } c ? Money.Round(c) : null, r.Orders, r.Doors, r.Qty))]);
    }
}
