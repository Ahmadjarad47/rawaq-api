using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>Reads projects as the API shows them: the money of each project is added up from its orders in one grouped query for the whole page (never one per row).</summary>
internal static class ProjectReader
{
    private static readonly OrderStatus[] OpenStatuses = [OrderStatus.Pending, OrderStatus.InProgress];

    /// <summary>R10: per project, over the orders that are not cancelled. A project with no such order is missing from the answer (use <see cref="ProjectTotals.Empty"/>).</summary>
    public static async Task<Dictionary<Guid, ProjectTotals>> TotalsAsync(IApplicationDbContext db, IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken)
    {
        if (projectIds.Count == 0)
        {
            return [];
        }

        var rows = await db.Orders.AsNoTracking()
            .Where(o => o.ProjectId != null && projectIds.Contains(o.ProjectId.Value) && o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.ProjectId!.Value)
            .Select(g => new
            {
                g.Key,
                Count = g.Count(),
                Total = g.Sum(o => o.Total),
                Invoiced = g.Sum(o => o.InvoiceNo != null ? o.Total : 0m),
                Paid = g.Sum(o => o.Paid),
                Open = g.Count(o => OpenStatuses.Contains(o.Status)),
            })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.Key, r => new ProjectTotals(r.Count, r.Total, r.Invoiced, r.Paid, r.Open));
    }

    public static async Task<ProjectTotals> TotalsOfAsync(IApplicationDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        (await TotalsAsync(db, [projectId], cancellationToken)).GetValueOrDefault(projectId, ProjectTotals.Empty);

    /// <summary>The retention held now: the percent of the invoiced total, zero once released.</summary>
    public static decimal HeldNow(ContractProject project, ProjectTotals totals) =>
        project.RetentionReleasedOn is null ? ContractProject.RetentionOf(project.RetentionPercent, totals.Invoiced) : 0m;

    public static async Task<ProjectResponse?> LoadAsync(IApplicationDbContext db, Guid id, CancellationToken cancellationToken)
    {
        var root = await (from p in db.ContractProjects.AsNoTracking()
                          where p.Id == id
                          join c in db.Customers.AsNoTracking() on p.CustomerId equals c.Id
                          select new { Project = p, CustomerName = c.Name }).FirstOrDefaultAsync(cancellationToken);
        if (root is null)
        {
            return null;
        }

        var project = root.Project;
        var totals = await TotalsOfAsync(db, id, cancellationToken);
        var orders = await db.Orders.AsNoTracking()
            .Where(o => o.ProjectId == id)
            .OrderBy(o => o.OrderDate).ThenBy(o => o.No)
            .Select(o => new ProjectOrderRow(o.Id, o.No, o.Phase, o.Stage, o.Status, o.Total, o.Paid, o.Total - o.Paid, o.InvoiceNo))
            .ToListAsync(cancellationToken);

        return new ProjectResponse(
            project.Id,
            project.No,
            project.Name,
            project.CustomerId,
            root.CustomerName,
            project.Site,
            project.Status,
            project.Notes,
            project.ExpectedHandover,
            project.HandedOverOn,
            totals.OrdersCount,
            totals.Total,
            totals.Invoiced,
            totals.Paid,
            totals.Due,
            new ProjectRetention(project.RetentionPercent, project.RetentionMonths, HeldNow(project, totals), project.RetentionDueOn, project.RetentionReleasedOn, project.RetentionReleasedAmount),
            orders,
            project.CreatedAt,
            project.Version);
    }
}
