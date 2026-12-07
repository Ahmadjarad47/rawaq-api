using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Crm.Customers.Queries.GetCustomerOptions;

internal sealed class GetCustomerOptionsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetCustomerOptionsQuery, IReadOnlyList<CustomerOption>>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 50;

    public async ValueTask<Result<IReadOnlyList<CustomerOption>>> Handle(GetCustomerOptionsQuery query, CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(query.Limit ?? DefaultLimit, 1, MaxLimit);

        var options = await CustomerQueries.Filtered(db, new CustomerFilter(query.Q, null, "active", null))
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new CustomerOption(c.Id, c.Name, c.Phone, c.Status))
            .Take(limit)
            .ToListAsync(cancellationToken);

        // The customer already chosen on the form stays in the list even when inactive or beyond the limit.
        if (query.IncludeId is { } includeId && options.TrueForAll(o => o.Id != includeId))
        {
            var chosen = await db.Customers.AsNoTracking()
                .Where(c => c.Id == includeId)
                .Select(c => new CustomerOption(c.Id, c.Name, c.Phone, c.Status))
                .FirstOrDefaultAsync(cancellationToken);
            if (chosen is not null)
            {
                options.Add(chosen);
            }
        }

        return options;
    }
}
