using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>Spec 20 R2: the customer of a project exists and is active.</summary>
internal static class ProjectChecks
{
    public static async Task<Result> EnsureCustomerAsync(this IApplicationDbContext db, Guid customerId, Guid? currentCustomerId, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.AsNoTracking().Where(c => c.Id == customerId).Select(c => new { c.Status }).FirstOrDefaultAsync(cancellationToken);
        if (customer is null)
        {
            return ProjectErrors.CustomerNotFound;
        }

        return customer.Status != CustomerStatus.Active && currentCustomerId != customerId ? ProjectErrors.CustomerInactive : Result.Success();
    }
}
