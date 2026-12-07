using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Common.Search;
using Rawaq.Application.Features.Crm.Contacts.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Crm.Contacts.Queries.GetContacts;

internal sealed class GetContactsQueryHandler(IApplicationDbContext db, ICacheService cache)
    : IQueryHandler<GetContactsQuery, PagedList<ContactListItem>>
{
    public async ValueTask<Result<PagedList<ContactListItem>>> Handle(GetContactsQuery query, CancellationToken cancellationToken)
    {
        var request = new PageRequest(query.Page, query.PageSize);

        Task<PagedList<ContactListItem>> Load(CancellationToken token) => PagedList<ContactListItem>.CreateAsync(
            ContactQueries.Filtered(db, query.Q).ByName().Select(c => new ContactListItem(c.Id, c.Name, c.Phone, c.Role, c.Company, c.Notes, c.CreatedAt, c.Version)),
            request,
            token);

        if (SearchPattern.IsUsable(query.Q))
        {
            return await Load(cancellationToken);
        }

        var key = CacheKeys.For("crm", "contacts:list", ("page", request.Page), ("size", request.Take));
        return await cache.GetOrSetAsync(key, Load, ["contacts"], TimeSpan.FromMinutes(5), cancellationToken);
    }
}
