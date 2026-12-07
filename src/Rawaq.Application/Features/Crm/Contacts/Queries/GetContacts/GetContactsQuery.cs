using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Crm.Contacts.Common;

namespace Rawaq.Application.Features.Crm.Contacts.Queries.GetContacts;

/// <summary>A page of the contact book by name; <c>Q</c> searches the name and the phone (R9). Cached (tag <c>contacts</c>, 5 minutes) unless <c>Q</c> is used.</summary>
public sealed record GetContactsQuery(string? Q, int Page, int PageSize) : IQuery<PagedList<ContactListItem>>;
