using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Queries.GetCustomerById;

internal sealed class GetCustomerByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetCustomerByIdQuery, CustomerResponse>
{
    public async ValueTask<Result<CustomerResponse>> Handle(GetCustomerByIdQuery query, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == query.Id, cancellationToken);
        return customer is null ? CustomerErrors.NotFound : customer.ToResponse();
    }
}
