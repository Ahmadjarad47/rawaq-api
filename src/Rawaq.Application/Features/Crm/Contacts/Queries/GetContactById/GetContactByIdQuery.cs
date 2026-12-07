using Rawaq.Application.Abstractions.Caching;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Contacts.Common;

namespace Rawaq.Application.Features.Crm.Contacts.Queries.GetContactById;

/// <summary>One contact book entry (cached by id for 10 minutes, tag <c>contacts:{id}</c>).</summary>
public sealed record GetContactByIdQuery(Guid Id) : ICachedQuery<ContactResponse>
{
    public string CacheKey => CacheKeys.For("crm", "contacts", ("id", Id));

    public IReadOnlyCollection<string> Tags => ["contacts", $"contacts:{Id}"];

    public TimeSpan? Duration => TimeSpan.FromMinutes(10);
}
