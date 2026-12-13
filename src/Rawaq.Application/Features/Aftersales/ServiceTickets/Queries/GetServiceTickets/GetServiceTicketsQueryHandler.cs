// The calls below are translated to SQL (LIKE), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Aftersales.ServiceTickets.Queries.GetServiceTickets;

internal sealed class GetServiceTicketsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetServiceTicketsQuery, PagedList<ServiceTicketListItem>>
{
    public async ValueTask<Result<PagedList<ServiceTicketListItem>>> Handle(GetServiceTicketsQuery query, CancellationToken cancellationToken)
    {
        var filter = query.Filter;
        var rows = from t in db.ServiceTickets.AsNoTracking()
                   join o in db.Orders.AsNoTracking() on t.OrderId equals o.Id
                   join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                   select new { t, o, c };

        if (filter.Status is { Length: > 0 } status and not "all")
        {
            var wanted = Enum.Parse<ServiceTicketStatus>(status, ignoreCase: true);
            rows = rows.Where(x => x.t.Status == wanted);
        }

        if (filter.TeamId is { } teamId)
        {
            rows = rows.Where(x => x.t.TeamId == teamId);
        }

        if (filter.From is { } from)
        {
            rows = rows.Where(x => x.t.VisitDate >= from);
        }

        if (filter.To is { } to)
        {
            rows = rows.Where(x => x.t.VisitDate <= to);
        }

        if (filter.InWarranty is { } inWarranty)
        {
            rows = rows.Where(x => x.t.InWarranty == inWarranty);
        }

        if (SearchPattern.IsUsable(filter.Q))
        {
            var text = SearchPattern.Contains(filter.Q!.Trim().ToLowerInvariant());
            var byName = SearchPattern.Contains(ArabicSearch.Normalize(filter.Q));
            if (SearchPattern.PhoneContains(filter.Q) is { } digits)
            {
                rows = rows.Where(x =>
                    EF.Functions.Like(x.t.No.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(x.t.ContactName.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(EF.Property<string>(x.c, "NameSearch"), byName, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(EF.Property<string>(x.t, "PhoneDigits"), digits, SearchPattern.EscapeCharacter)
                    || db.DoorUnits.Any(u => u.Id == x.t.DoorUnitId && EF.Functions.Like(u.Code.ToLower(), text, SearchPattern.EscapeCharacter)));
            }
            else
            {
                rows = rows.Where(x =>
                    EF.Functions.Like(x.t.No.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(x.t.ContactName.ToLower(), text, SearchPattern.EscapeCharacter)
                    || EF.Functions.Like(EF.Property<string>(x.c, "NameSearch"), byName, SearchPattern.EscapeCharacter)
                    || db.DoorUnits.Any(u => u.Id == x.t.DoorUnitId && EF.Functions.Like(u.Code.ToLower(), text, SearchPattern.EscapeCharacter)));
            }
        }

        return await PagedList<ServiceTicketListItem>.CreateAsync(
            rows.OrderByDescending(x => x.t.CreatedAt).ThenByDescending(x => x.t.Id)
                .Select(x => new ServiceTicketListItem(
                    x.t.Id,
                    x.t.No,
                    x.t.Status,
                    x.t.OrderId,
                    x.o.No,
                    x.c.Name,
                    db.DoorUnits.Where(u => u.Id == x.t.DoorUnitId).Select(u => u.Code).FirstOrDefault(),
                    x.t.ContactName,
                    x.t.ContactPhone,
                    x.t.VisitDate,
                    x.t.VisitWindow,
                    db.Teams.Where(team => team.Id == x.t.TeamId).Select(team => team.Name).FirstOrDefault(),
                    x.t.InWarranty,
                    x.t.CreatedAt)),
            new PageRequest(query.Page, query.PageSize),
            cancellationToken);
    }
}
