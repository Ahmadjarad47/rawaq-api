using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.MarginWatch.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.MarginWatch.Queries.GetMarginWatchSummary;

internal sealed class GetMarginWatchSummaryQueryHandler(MarginWatchLoader loader, IApplicationDbContext db) : IQueryHandler<GetMarginWatchSummaryQuery, MarginWatchSummaryResponse>
{
    public async ValueTask<Result<MarginWatchSummaryResponse>> Handle(GetMarginWatchSummaryQuery query, CancellationToken cancellationToken)
    {
        var data = await loader.LoadAsync(null, cancellationToken);
        var below = data.Evaluate(withDrivers: false).Where(l => l.Below).Select(l => l.Row).ToList();
        var worst = below.OrderBy(r => r.Margin).ThenBy(r => r.DocNo, StringComparer.Ordinal).FirstOrDefault();
        var last = await db.CostChanges.AsNoTracking().MaxAsync(c => (DateTimeOffset?)c.ChangedAt, cancellationToken);
        return new MarginWatchSummaryResponse(
            below.Count,
            below.Count(r => r.Kind == MarginWatchKinds.Quote),
            below.Count(r => r.Kind == MarginWatchKinds.Order),
            data.Uncosted,
            decimal.Round(below.Sum(r => r.LossKwd), 3, MidpointRounding.AwayFromZero),
            data.Settings.MinMarginPercent,
            worst is null ? null : new MarginWorstResponse(worst.Margin, worst.DocNo),
            last);
    }
}
