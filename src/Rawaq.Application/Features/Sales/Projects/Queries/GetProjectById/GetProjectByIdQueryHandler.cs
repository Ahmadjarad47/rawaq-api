using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Queries.GetProjectById;

internal sealed class GetProjectByIdQueryHandler(IApplicationDbContext db, ICacheService cache) : IQueryHandler<GetProjectByIdQuery, ProjectResponse>
{
    public async ValueTask<Result<ProjectResponse>> Handle(GetProjectByIdQuery query, CancellationToken cancellationToken)
    {
        var key = CacheKeys.For("sales", "projects:detail", ("id", query.Id));
        var found = await cache.GetOrSetAsync(
            key, token => ProjectReader.LoadAsync(db, query.Id, token), [$"projects:{query.Id}", "orders", "customers"], TimeSpan.FromMinutes(5), cancellationToken);
        return found is null ? ProjectErrors.NotFound : found;
    }
}
