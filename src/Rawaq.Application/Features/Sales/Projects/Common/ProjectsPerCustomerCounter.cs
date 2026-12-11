using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>Source <c>projects</c> for a customer delete (spec 20 section 2): a customer with contract projects is not deleted. Served by the index on (customer_id, status).</summary>
internal sealed class ProjectsPerCustomerCounter(IApplicationDbContext db) : IUsageCounter<Customer>
{
    public string Source => "projects";

    public Task<int> CountAsync(Customer target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.ContractProjects.CountAsync(p => p.CustomerId == id, cancellationToken);
    }
}
