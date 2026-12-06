using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Queries.GetUserById;

/// <summary>One user with exceptions and effective permissions. Needs <c>users.view</c>, or it is the caller own record.</summary>
public sealed record GetUserByIdQuery(Guid Id) : IQuery<UserDetail>;
