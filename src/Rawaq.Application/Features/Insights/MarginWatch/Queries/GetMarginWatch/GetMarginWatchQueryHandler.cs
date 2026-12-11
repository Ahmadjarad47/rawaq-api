using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Insights.MarginWatch.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Insights.MarginWatch.Queries.GetMarginWatch;

internal sealed class GetMarginWatchQueryHandler(MarginWatchLoader loader) : IQueryHandler<GetMarginWatchQuery, PagedList<MarginWatchRow>>
{
    public async ValueTask<Result<PagedList<MarginWatchRow>>> Handle(GetMarginWatchQuery query, CancellationToken cancellationToken)
    {
        var data = await loader.LoadAsync(null, cancellationToken);
        var rows = MarginWatchView.Apply(data.Evaluate(), query.Filter);
        var request = new PageRequest(query.Page, query.PageSize);
        return new PagedList<MarginWatchRow>([.. rows.Skip(request.Skip).Take(request.Take)], Math.Max(request.Page, 1), request.Take, rows.Count);
    }
}
