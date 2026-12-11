using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Contractors.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Sales.Contractors.Queries.GetContractor;

internal sealed class GetContractorQueryHandler(IApplicationDbContext db, ICacheService cache) : IQueryHandler<GetContractorQuery, ContractorResponse>
{
    public async ValueTask<Result<ContractorResponse>> Handle(GetContractorQuery query, CancellationToken cancellationToken)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == query.CustomerId, cancellationToken))
        {
            return CustomerErrors.NotFound;
        }

        var key = CacheKeys.For("sales", "contractor", ("customer", query.CustomerId));
        return await cache.GetOrSetAsync(
            key, token => ContractorReader.LoadAsync(db, query.CustomerId, token), [$"contractor-pricing:{query.CustomerId}", "products"], TimeSpan.FromMinutes(5), cancellationToken);
    }
}
