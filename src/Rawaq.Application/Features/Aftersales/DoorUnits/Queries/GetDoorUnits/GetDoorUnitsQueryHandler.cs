// The calls below are translated to SQL (LIKE), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Features.Aftersales.DoorUnits.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.DoorUnits.Queries.GetDoorUnits;

internal sealed class GetDoorUnitsQueryHandler(IApplicationDbContext db, IClock clock) : IQueryHandler<GetDoorUnitsQuery, PagedList<DoorUnitListItem>>
{
    public async ValueTask<Result<PagedList<DoorUnitListItem>>> Handle(GetDoorUnitsQuery query, CancellationToken cancellationToken)
    {
        var filter = query.Filter;
        var today = clock.Today;
        var rows = from u in db.DoorUnits.AsNoTracking()
                   join o in db.Orders.AsNoTracking() on u.OrderId equals o.Id
                   join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                   select new { u, o, c };

        if (filter.OrderId is { } orderId)
        {
            rows = rows.Where(x => x.u.OrderId == orderId);
        }

        if (filter.TeamId is { } teamId)
        {
            rows = rows.Where(x => x.u.InstalledByTeamId == teamId);
        }

        if (filter.Active is { } active)
        {
            rows = rows.Where(x => x.u.Active == active);
        }

        rows = filter.Warranty switch
        {
            "active" => rows.Where(x => x.u.WarrantyEndsOn >= today),
            "expired" => rows.Where(x => x.u.WarrantyEndsOn < today),
            _ => rows,
        };

        if (SearchPattern.IsUsable(filter.Q))
        {
            var byCode = SearchPattern.Contains(filter.Q!.Trim().ToLowerInvariant());
            var byName = SearchPattern.Contains(ArabicSearch.Normalize(filter.Q));
            if (SearchPattern.PhoneContains(filter.Q) is { } digits)
            {
                rows = rows.Where(x =>
                    EF.Functions.Like(x.u.Code.ToLower(), byCode, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(EF.Property<string>(x.c, "NameSearch"), byName, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(EF.Property<string>(x.c, "PhoneDigits"), digits, SearchPattern.EscapeCharacter));
            }
            else
            {
                rows = rows.Where(x =>
                    EF.Functions.Like(x.u.Code.ToLower(), byCode, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(EF.Property<string>(x.c, "NameSearch"), byName, SearchPattern.EscapeCharacter));
            }
        }

        var page = await PagedList<DoorUnitListRow>.CreateAsync(
            rows.OrderByDescending(x => x.u.InstalledOn).ThenBy(x => x.u.Code)
                .Select(x => new DoorUnitListRow(
                    x.u.Id,
                    x.u.Code,
                    x.u.OrderId,
                    x.o.No,
                    x.c.Name,
                    x.u.ProductNameAr,
                    x.u.ProductNameEn,
                    x.u.InstalledOn,
                    x.u.WarrantyEndsOn,
                    x.u.NextMaintenanceOn,
                    db.ServiceTickets.Count(t => t.DoorUnitId == x.u.Id && (t.Status == ServiceTicketStatus.Open || t.Status == ServiceTicketStatus.Scheduled)),
                    x.u.Active)),
            new PageRequest(query.Page, query.PageSize),
            cancellationToken);

        var items = page.Items.Select(r => new DoorUnitListItem(
            r.Id, r.Code, r.OrderId, r.OrderNo, r.CustomerName, r.ProductName, r.ProductNameEn, r.InstalledOn, r.WarrantyEndsOn, today <= r.WarrantyEndsOn, r.NextMaintenanceOn, r.OpenTickets, r.Active)).ToList();
        return new PagedList<DoorUnitListItem>(items, page.Page, page.PageSize, page.Total);
    }
}
