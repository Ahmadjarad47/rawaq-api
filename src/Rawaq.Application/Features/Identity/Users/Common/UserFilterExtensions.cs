// The calls below are translated to SQL (lower(x) / strpos), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311, CA1862
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Common;

internal static class UserFilterExtensions
{
    /// <summary>Not archived users matching the filter, in the requested order (name by default), id as the tie breaker.</summary>
    public static IQueryable<User> Apply(this IQueryable<User> users, UserFilter filter)
    {
        var query = users.Where(u => u.DeletedAt == null);
        if (filter.RoleId is { } roleId)
        {
            query = query.Where(u => u.RoleId == roleId);
        }

        if (filter.Status is { } status)
        {
            query = query.Where(u => u.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(filter.Department))
        {
            var department = filter.Department.Trim();
            query = query.Where(u => u.Department == department);
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var q = filter.Q.Trim().ToLowerInvariant();
            var digits = new string([.. q.Where(char.IsAsciiDigit)]);
            query = digits.Length > 2
                ? query.Where(u => EF.Property<string>(u, "PhoneDigits").Contains(digits)
                    || u.Name.ToLower().Contains(q) || u.NameEn.ToLower().Contains(q) || u.Email.Contains(q)
                    || u.JobTitle.ToLower().Contains(q) || u.Department.ToLower().Contains(q))
                : query.Where(u => u.Name.ToLower().Contains(q) || u.NameEn.ToLower().Contains(q) || u.Email.Contains(q)
                    || u.JobTitle.ToLower().Contains(q) || u.Department.ToLower().Contains(q));
        }

        var descending = filter.Sort?.StartsWith('-') == true;
        return filter.Sort?.TrimStart('-') switch
        {
            "role" => Order(query, u => u.Role.Name, descending),
            "status" => Order(query, u => u.Status == UserStatus.Active ? 0 : u.Status == UserStatus.Invited ? 1 : u.Status == UserStatus.Suspended ? 2 : 3, descending),
            "lastLogin" => Order(query, u => u.LastLoginAt, descending),
            "createdAt" => Order(query, u => u.CreatedAt, descending),
            _ => Order(query, u => u.Name, descending),
        };
    }

    private static IOrderedQueryable<User> Order<TKey>(IQueryable<User> query, Expression<Func<User, TKey>> key, bool descending) =>
        (descending ? query.OrderByDescending(key) : query.OrderBy(key)).ThenBy(u => u.Id);
}
