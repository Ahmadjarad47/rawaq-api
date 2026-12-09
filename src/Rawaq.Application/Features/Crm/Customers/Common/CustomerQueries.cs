// The Like calls are translated to SQL (LIKE on the trigram indexed columns), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Crm;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Common.Search;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>The customer list query shared by the list and the export: filters (R9), the left join with the order totals, and the sorting.</summary>
internal static class CustomerQueries
{
    /// <summary>The filtered customers (no tracking).</summary>
    public static IQueryable<Customer> Filtered(IApplicationDbContext db, CustomerFilter filter)
    {
        var customers = db.Customers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Type))
        {
            var type = filter.Type.Trim();
            customers = customers.Where(c => c.Type == type);
        }

        customers = filter.Status switch
        {
            "active" => customers.Where(c => c.Status == CustomerStatus.Active),
            "inactive" => customers.Where(c => c.Status == CustomerStatus.Inactive),
            _ => customers,
        };

        return SearchPattern.IsUsable(filter.Q) ? WithText(customers, filter.Q!) : customers;
    }

    /// <summary>
    /// R9: the normalised text against <c>name_search</c> (trigram), the plain lower-case text against the city and e-mail (the expression of the
    /// third trigram index, written the same way), and, with at least three digits, the digits against <c>phone_digits</c> (trigram).
    /// </summary>
    private static IQueryable<Customer> WithText(IQueryable<Customer> customers, string q)
    {
        var byName = SearchPattern.Contains(ArabicSearch.Normalize(q));
        var byPlace = SearchPattern.Contains(q.Trim().ToLowerInvariant());

        if (SearchPattern.PhoneContains(q) is { } byPhone)
        {
            return customers.Where(c =>
                EF.Functions.Like(EF.Property<string>(c, "NameSearch"), byName, SearchPattern.EscapeCharacter)
                || EF.Functions.Like((c.City ?? string.Empty) + " " + (c.Email!.ToLower() ?? string.Empty), byPlace, SearchPattern.EscapeCharacter)
                || EF.Functions.Like(EF.Property<string>(c, "PhoneDigits"), byPhone, SearchPattern.EscapeCharacter));
        }

        return customers.Where(c =>
            EF.Functions.Like(EF.Property<string>(c, "NameSearch"), byName, SearchPattern.EscapeCharacter)
            || EF.Functions.Like((c.City ?? string.Empty) + " " + (c.Email!.ToLower() ?? string.Empty), byPlace, SearchPattern.EscapeCharacter));
    }

    /// <summary>The filtered customers left-joined with their order totals (R5).</summary>
    public static IQueryable<CustomerRow> WithStats(IQueryable<Customer> customers, ICustomerOrderStats stats) =>
        from c in customers
        join s in stats.Totals() on c.Id equals s.CustomerId into joined
        from s in joined.DefaultIfEmpty()
        select new CustomerRow
        {
            Customer = c,
            Orders = (int?)s!.Orders ?? 0,
            Total = (decimal?)s!.Total ?? 0m,
            Paid = (decimal?)s!.Paid ?? 0m,
        };

    /// <summary>Sorts by <c>name</c> (default), <c>created</c>, <c>orders</c>, <c>total</c> or <c>outstanding</c>; <c>-</c> in front for descending. Ties break by name then id.</summary>
    /// <summary>True when the sort needs the order totals to order rows (<c>orders</c>, <c>total</c>, <c>outstanding</c>).</summary>
    public static bool SortsByTotals(string? sort) => (sort?.TrimStart('-')) is "orders" or "total" or "outstanding";

    /// <summary>The same order as <see cref="Sorted"/> for the sorts that do not need the totals (<c>name</c>, <c>created</c>).</summary>
    public static IOrderedQueryable<Customer> SortedCustomers(IQueryable<Customer> customers, string? sort)
    {
        var descending = sort?.StartsWith('-') == true;
        var ordered = (sort?.TrimStart('-')) switch
        {
            "created" => descending ? customers.OrderByDescending(c => c.CreatedAt) : customers.OrderBy(c => c.CreatedAt),
            _ => descending ? customers.OrderByDescending(c => c.Name) : customers.OrderBy(c => c.Name),
        };

        return ordered.ThenBy(c => c.Name).ThenBy(c => c.Id);
    }

    public static IOrderedQueryable<CustomerRow> Sorted(IQueryable<CustomerRow> rows, string? sort)
    {
        var descending = sort?.StartsWith('-') == true;
        var ordered = (sort?.TrimStart('-')) switch
        {
            "created" => descending ? rows.OrderByDescending(r => r.Customer.CreatedAt) : rows.OrderBy(r => r.Customer.CreatedAt),
            "orders" => descending ? rows.OrderByDescending(r => r.Orders) : rows.OrderBy(r => r.Orders),
            "total" => descending ? rows.OrderByDescending(r => r.Total) : rows.OrderBy(r => r.Total),
            "outstanding" => descending ? rows.OrderByDescending(r => r.Total - r.Paid) : rows.OrderBy(r => r.Total - r.Paid),
            _ => descending ? rows.OrderByDescending(r => r.Customer.Name) : rows.OrderBy(r => r.Customer.Name),
        };

        return ordered.ThenBy(r => r.Customer.Name).ThenBy(r => r.Customer.Id);
    }

    public static IQueryable<CustomerListItem> ToItems(this IQueryable<CustomerRow> rows) =>
        rows.Select(r => new CustomerListItem(
            r.Customer.Id,
            r.Customer.Name,
            r.Customer.Type,
            r.Customer.Phone,
            r.Customer.Email,
            r.Customer.City,
            r.Customer.Status,
            r.Customer.CreatedAt,
            r.Orders,
            r.Total,
            r.Paid,
            r.Total - r.Paid,
            r.Customer.Version));
}
