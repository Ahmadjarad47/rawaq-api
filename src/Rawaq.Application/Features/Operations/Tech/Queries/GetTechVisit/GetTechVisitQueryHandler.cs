using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechVisit;

internal sealed class GetTechVisitQueryHandler(TechScope scope, TechVisitReader reader) : IQueryHandler<GetTechVisitQuery, TechVisitResponse>
{
    public async ValueTask<Result<TechVisitResponse>> Handle(GetTechVisitQuery query, CancellationToken cancellationToken)
    {
        if (!await scope.OwnsVisitAsync(query.Id, cancellationToken) || await reader.LoadAsync(query.Id, scope.UserId, cancellationToken) is not { } visit)
        {
            return ServiceTicketErrors.NotFound;
        }

        return visit;
    }
}
