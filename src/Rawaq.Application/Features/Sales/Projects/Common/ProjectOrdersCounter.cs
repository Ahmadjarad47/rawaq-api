using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>Source <c>orders</c> for a project delete (spec 20 R15): every order of the project counts, cancelled ones too. Served by the partial index on <c>project_id</c>.</summary>
internal sealed class ProjectOrdersCounter(IApplicationDbContext db) : IUsageCounter<ContractProject>
{
    public string Source => "orders";

    public Task<int> CountAsync(ContractProject target, CancellationToken cancellationToken)
    {
        var id = target.Id;
        return db.Orders.CountAsync(o => o.ProjectId == id, cancellationToken);
    }
}
