using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Users.Queries.GetUsers;

internal sealed class GetUsersQueryHandler(IApplicationDbContext db, ICacheService cache)
    : IQueryHandler<GetUsersQuery, PagedList<UserListItem>>
{
    public async ValueTask<Result<PagedList<UserListItem>>> Handle(GetUsersQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);
        Task<PagedList<UserListItem>> Load(CancellationToken token) => PagedList<UserListItem>.CreateAsync(
            db.Users.AsNoTracking().Apply(query.Filter).Select(UserMapping.ListItem), request, token);

        // Free-text search has a low hit rate: it is never cached.
        if (!string.IsNullOrWhiteSpace(query.Filter.Q))
        {
            return await Load(cancellationToken);
        }

        var key = CacheKeys.For(
            "users",
            "list",
            ("role", query.Filter.RoleId),
            ("status", query.Filter.Status),
            ("department", query.Filter.Department?.Trim()),
            ("sort", query.Filter.Sort),
            ("page", request.Page),
            ("size", request.Take));
        return await cache.GetOrSetAsync(key, Load, ["users"], TimeSpan.FromMinutes(5), cancellationToken);
    }
}
