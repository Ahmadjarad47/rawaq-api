using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Queries.GetUserById;

/// <summary>
/// The permission check comes before the cache: the cached value is the same for everyone, so who may read it
/// is decided here, per caller, and never by the cache key.
/// </summary>
internal sealed class GetUserByIdQueryHandler(IApplicationDbContext db, ICacheService cache, UserGuards guards, IUserContext userContext)
    : IQueryHandler<GetUserByIdQuery, UserDetail>
{
    public async ValueTask<Result<UserDetail>> Handle(GetUserByIdQuery query, CancellationToken cancellationToken)
    {
        if (query.Id != userContext.UserId && !await guards.HasPermissionAsync(Permissions.UsersView, cancellationToken))
        {
            return IdentityErrors.Forbidden;
        }

        var detail = await cache.GetOrSetConditionalAsync<UserDetail?>(
            CacheKeys.For("users", "detail", ("id", query.Id)),
            async token =>
            {
                var user = await db.Users.AsNoTracking().WithAccess()
                    .FirstOrDefaultAsync(u => u.Id == query.Id && u.DeletedAt == null, token);
                return user is null ? new CacheResult<UserDetail?>(null, Store: false) : new CacheResult<UserDetail?>(user.ToDetail());
            },
            [$"users:{query.Id}"],
            TimeSpan.FromMinutes(10),
            cancellationToken);
        return detail is null ? UserErrors.NotFound : detail;
    }
}
