using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Queries.GetUsers;

/// <summary>A page of users. Cached (tag <c>users</c>) unless the free-text filter <c>Q</c> is used.</summary>
public sealed record GetUsersQuery(UserFilter Filter, int Page, int PageSize) : IQuery<PagedList<UserListItem>>;
