using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.TeamPerformance.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Queries.GetTeamPerformance;

internal sealed class GetTeamPerformanceQueryHandler(TeamPerformanceLoader loader) : IQueryHandler<GetTeamPerformanceQuery, TeamPerformanceResponse>
{
    public async ValueTask<Result<TeamPerformanceResponse>> Handle(GetTeamPerformanceQuery query, CancellationToken cancellationToken) =>
        !TeamPerformanceRules.IsRangeValid(query.From, query.To)
            ? TeamPerformanceErrors.RangeInvalid
            : await loader.LoadAsync(query.From, query.To, TeamPerformanceKinds.Parse(query.Kind), query.CommissionVisible, query.Today, cancellationToken);
}
