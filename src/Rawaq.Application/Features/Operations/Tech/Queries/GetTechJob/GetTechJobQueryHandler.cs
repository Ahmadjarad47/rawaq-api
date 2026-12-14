using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechJob;

internal sealed class GetTechJobQueryHandler(TechScope scope, TechJobReader reader) : IQueryHandler<GetTechJobQuery, TechJobResponse>
{
    public async ValueTask<Result<TechJobResponse>> Handle(GetTechJobQuery query, CancellationToken cancellationToken)
    {
        if (!await scope.OwnsJobAsync(query.Id, cancellationToken) || await reader.LoadAsync(query.Id, scope.UserId, cancellationToken) is not { } job)
        {
            return JobErrors.NotFound;
        }

        return job;
    }
}
