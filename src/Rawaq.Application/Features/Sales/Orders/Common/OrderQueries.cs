// The Like and ToLower calls are translated to SQL (LIKE on the trigram indexed expressions), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>The order list query shared by the list and the export: the filters, the join with the customer, the sorting and the paging (spec 06 section 5).</summary>
internal static class OrderQueries
{
    private static readonly OrderStatus[] ActiveStatuses = [OrderStatus.Pending, OrderStatus.InProgress];

    /// <summary>The orders of a filter with their customer's name, sorted. "Today" decides overdue and due soon, so it is a parameter (R17).</summary>
    public static IQueryable<OrderRow> Rows(IApplicationDbContext db, OrderFilter filter, DateOnly today)
    {
        var pairs = from o in db.Orders.AsNoTracking()
                    join c in db.Customers.AsNoTracking() on o.CustomerId equals c.Id
                    select new { o, c };

        // R16: the status filters are mutually exclusive, like the status key: a late active order is overdue only.
        pairs = filter.Status switch
        {
            "pending" => pairs.Where(x => x.o.Status == OrderStatus.Pending && x.o.DueDate >= today),
            "in-progress" => pairs.Where(x => x.o.Status == OrderStatus.InProgress && x.o.DueDate >= today),
            "completed" => pairs.Where(x => x.o.Status == OrderStatus.Completed),
            "cancelled" => pairs.Where(x => x.o.Status == OrderStatus.Cancelled),
            "overdue" => pairs.Where(x => ActiveStatuses.Contains(x.o.Status) && x.o.DueDate < today),
            _ => pairs,
        };

        if (filter.Active is { } active)
        {
            pairs = active ? pairs.Where(x => ActiveStatuses.Contains(x.o.Status)) : pairs.Where(x => !ActiveStatuses.Contains(x.o.Status));
        }

        pairs = filter.Pay switch
        {
            "unpaid" => pairs.Where(x => x.o.Paid <= 0),
            "paid" => pairs.Where(x => x.o.Paid > 0 && x.o.Paid >= x.o.Total),
            "partial" => pairs.Where(x => x.o.Paid > 0 && x.o.Paid < x.o.Total),
            _ => pairs,
        };

        if (filter.Stage is { } stage)
        {
            pairs = pairs.Where(x => x.o.Stage == stage);
        }

        if (filter.CustomerId is { } customerId)
        {
            pairs = pairs.Where(x => x.o.CustomerId == customerId);
        }

        if (filter.ProjectId is { } projectId)
        {
            pairs = pairs.Where(x => x.o.ProjectId == projectId);
        }

        if (filter.DueWithinDays is { } days)
        {
            var end = today.AddDays(days);
            pairs = pairs.Where(x => ActiveStatuses.Contains(x.o.Status) && x.o.DueDate >= today && x.o.DueDate <= end);
        }

        if (filter.From is { } from)
        {
            pairs = pairs.Where(x => x.o.OrderDate >= from);
        }

        if (filter.To is { } to)
        {
            pairs = pairs.Where(x => x.o.OrderDate <= to);
        }

        if (SearchPattern.IsUsable(filter.Q))
        {
            // The number and the site against the trigram index on lower(order_no || ' ' || site); the customer name normalised (spec 04 R9) against name_search.
            var byOrder = SearchPattern.Contains(filter.Q!.Trim().ToLowerInvariant());
            var byName = SearchPattern.Contains(ArabicSearch.Normalize(filter.Q));
            pairs = pairs.Where(x =>
                EF.Functions.Like((x.o.No + " " + x.o.Site).ToLower(), byOrder, SearchPattern.EscapeCharacter)
                || EF.Functions.Like(EF.Property<string>(x.c, "NameSearch"), byName, SearchPattern.EscapeCharacter));
        }

        var sorted = filter.Sort switch
        {
            "due" => pairs.OrderBy(x => x.o.DueDate).ThenBy(x => x.o.No),
            "amount" => pairs.OrderByDescending(x => x.o.Total).ThenBy(x => x.o.No),
            _ => pairs.OrderByDescending(x => x.o.OrderDate).ThenByDescending(x => x.o.No),
        };

        return sorted.Select(x => new OrderRow
        {
            Id = x.o.Id,
            No = x.o.No,
            CustomerId = x.o.CustomerId,
            CustomerName = x.c.Name,
            Site = x.o.Site,
            Status = x.o.Status,
            Stage = x.o.Stage,
            OrderDate = x.o.OrderDate,
            DueDate = x.o.DueDate,
            DoorCount = x.o.DoorCount,
            Total = x.o.Total,
            Paid = x.o.Paid,
            InvoiceNo = x.o.InvoiceNo,
            InvoicedAt = x.o.InvoicedAt,
            Version = x.o.Version,
            ProjectId = x.o.ProjectId,
            Phase = x.o.Phase,
        });
    }

    /// <summary>
    /// One page of the list. With <paramref name="includes"/> the lines and/or the payments of the page's orders come in one extra query each, keyed by the page's order ids (never one per row).
    /// </summary>
    public static async Task<PagedList<OrderListItem>> PageAsync(
        IApplicationDbContext db, IQueryable<OrderRow> rows, PageRequest request, DateOnly today, OrderIncludes includes, CancellationToken cancellationToken)
    {
        var total = await rows.CountAsync(cancellationToken);
        var page = await rows.Skip(request.Skip).Take(request.Take).ToListAsync(cancellationToken);
        var ids = page.ConvertAll(r => r.Id);
        var items = includes.Items && ids.Count > 0 ? await OrderReader.ItemsAsync(db, ids, cancellationToken) : [];
        var payments = includes.Payments && ids.Count > 0 ? await OrderReader.PaymentsAsync(db, ids, cancellationToken) : [];
        return new PagedList<OrderListItem>(
            [
                .. page.Select(r => r.ToItem(today) with
                {
                    Items = includes.Items ? items.GetValueOrDefault(r.Id, []) : null,
                    Payments = includes.Payments ? payments.GetValueOrDefault(r.Id, []) : null,
                }),
            ],
            Math.Max(request.Page, 1),
            request.Take,
            total);
    }
}
