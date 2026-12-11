// The Like and ToLower calls are translated to SQL (LIKE on the indexed expression), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Queries.GetProjects;

internal sealed class GetProjectsQueryHandler(IApplicationDbContext db, ICacheService cache) : IQueryHandler<GetProjectsQuery, PagedList<ProjectListItem>>
{
    public async ValueTask<Result<PagedList<ProjectListItem>>> Handle(GetProjectsQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        var filter = query.Filter;

        Task<PagedList<ProjectListItem>> Load(CancellationToken token) => PageAsync(filter, request, token);

        if (SearchPattern.IsUsable(filter.Q))
        {
            return await Load(cancellationToken);
        }

        var key = CacheKeys.For(
            "sales",
            "projects:list",
            ("customer", filter.CustomerId),
            ("status", filter.Status),
            ("sort", filter.Sort),
            ("page", request.Page),
            ("size", request.Take));
        return await cache.GetOrSetAsync(key, Load, ["projects", "orders", "customers"], TimeSpan.FromMinutes(5), cancellationToken);
    }

    private async Task<PagedList<ProjectListItem>> PageAsync(ProjectFilter filter, PageRequest request, CancellationToken cancellationToken)
    {
        var pairs = from p in db.ContractProjects.AsNoTracking()
                    join c in db.Customers.AsNoTracking() on p.CustomerId equals c.Id
                    select new { p, c };

        if (filter.CustomerId is { } customerId)
        {
            pairs = pairs.Where(x => x.p.CustomerId == customerId);
        }

        pairs = filter.Status switch
        {
            "active" => pairs.Where(x => x.p.Status == ProjectStatus.Active),
            "handed-over" => pairs.Where(x => x.p.Status == ProjectStatus.HandedOver),
            "closed" => pairs.Where(x => x.p.Status == ProjectStatus.Closed),
            _ => pairs,
        };

        if (SearchPattern.IsUsable(filter.Q))
        {
            var byText = SearchPattern.Contains(filter.Q!.Trim().ToLowerInvariant());
            var byName = SearchPattern.Contains(ArabicSearch.Normalize(filter.Q));
            pairs = pairs.Where(x =>
                EF.Functions.Like(EF.Property<string>(x.p, "NameSearch"), byName, SearchPattern.EscapeCharacter)
                || EF.Functions.Like((x.p.No + " " + x.p.Site).ToLower(), byText, SearchPattern.EscapeCharacter)
                || EF.Functions.Like(EF.Property<string>(x.c, "NameSearch"), byName, SearchPattern.EscapeCharacter));
        }

        var sorted = filter.Sort switch
        {
            "name" => pairs.OrderBy(x => x.p.Name).ThenBy(x => x.p.No),
            "due" => pairs.OrderBy(x => x.p.ExpectedHandover == null).ThenBy(x => x.p.ExpectedHandover).ThenBy(x => x.p.No),
            _ => pairs.OrderByDescending(x => x.p.CreatedAt).ThenByDescending(x => x.p.No),
        };

        var total = await sorted.CountAsync(cancellationToken);
        var page = await sorted.Skip(request.Skip).Take(request.Take).Select(x => new
        {
            x.p.Id,
            x.p.No,
            x.p.Name,
            x.p.CustomerId,
            CustomerName = x.c.Name,
            x.p.Site,
            x.p.Status,
            x.p.RetentionPercent,
            x.p.RetentionReleasedOn,
            x.p.ExpectedHandover,
            x.p.Version,
        }).ToListAsync(cancellationToken);

        var totals = await ProjectReader.TotalsAsync(db, page.ConvertAll(r => r.Id), cancellationToken);
        var items = page.ConvertAll(r =>
        {
            var t = totals.GetValueOrDefault(r.Id, ProjectTotals.Empty);
            var held = r.RetentionReleasedOn is null ? ContractProject.RetentionOf(r.RetentionPercent, t.Invoiced) : 0m;
            return new ProjectListItem(r.Id, r.No, r.Name, r.CustomerId, r.CustomerName, r.Site, r.Status, t.OrdersCount, t.Total, t.Invoiced, t.Paid, t.Due, held, r.ExpectedHandover, r.Version);
        });
        return new PagedList<ProjectListItem>(items, Math.Max(request.Page, 1), request.Take, total);
    }
}
