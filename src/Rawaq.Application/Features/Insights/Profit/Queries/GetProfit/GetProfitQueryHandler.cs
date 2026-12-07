using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Common;
using Rawaq.Application.Features.Insights.Profit.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.Profit.Queries.GetProfit;

internal sealed class GetProfitQueryHandler(IRawSql sql) : IQueryHandler<GetProfitQuery, ProfitResponse>
{
    public async ValueTask<Result<ProfitResponse>> Handle(GetProfitQuery query, CancellationToken cancellationToken)
    {
        DateOnly? from;
        DateOnly? to = null;
        if (query.IsRange)
        {
            if (query.From is not { } start || query.To is not { } end || !DateRanges.IsValid(start, end))
            {
                return InsightsErrors.InvalidRange;
            }

            (from, to) = (start, end);
        }
        else if (!ProfitPeriods.IsKnown(query.PeriodKey))
        {
            return InsightsErrors.InvalidPeriod;
        }
        else
        {
            from = ProfitPeriods.Start(query.PeriodKey, query.Today);
        }

        var stats = await ProfitSql.StatsAsync(sql, from, to, cancellationToken);
        var byType = await ProfitSql.ByTypeAsync(sql, from, to, cancellationToken);
        var byCustomer = await ProfitSql.ByCustomerAsync(sql, from, to, query.Limit, cancellationToken);
        return new ProfitResponse(query.PeriodKey, from, stats, byType, byCustomer, to);
    }
}
