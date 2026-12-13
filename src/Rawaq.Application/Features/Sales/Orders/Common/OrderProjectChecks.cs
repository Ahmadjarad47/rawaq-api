using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>Spec 20 R4 and R5: the contract project of an order.</summary>
internal static class OrderProjectChecks
{
    /// <summary>
    /// The project exists (<c>Order.ProjectNotFound</c>), belongs to the order's customer (<c>Order.ProjectCustomerMismatch</c>, R4) and, when the order is new to it, is not
    /// closed (<c>Project.Closed</c>, R5; an old order keeps its closed project). The project is touched (its totals change with the order), and so is the project the order
    /// left (<paramref name="currentProjectId"/>). Nothing to check for an order with no project.
    /// </summary>
    public static async Task<Result> EnsureProjectAsync(
        this IApplicationDbContext db, Guid? projectId, Guid customerId, Guid? currentProjectId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (currentProjectId is { } left && left != projectId)
        {
            await db.TouchProjectAsync(left, at, cancellationToken);
        }

        if (projectId is not { } id)
        {
            return Result.Success();
        }

        var project = await db.ContractProjects.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (project is null)
        {
            return OrderErrors.ProjectNotFound;
        }

        if (project.CustomerId != customerId)
        {
            return OrderErrors.ProjectCustomerMismatch;
        }

        if (currentProjectId != id && project.CanTakeOrders() is { IsFailure: true } closed)
        {
            return closed;
        }

        project.Touch(at, null);
        return Result.Success();
    }
}
