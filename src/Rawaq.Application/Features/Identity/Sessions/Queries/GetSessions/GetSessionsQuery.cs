using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Sessions.Common;

namespace Rawaq.Application.Features.Identity.Sessions.Queries.GetSessions;

/// <summary>Active sessions of everyone, or of one user (needs <c>users.view</c>).</summary>
public sealed record GetSessionsQuery(Guid? UserId) : IQuery<IReadOnlyList<SessionResponse>>;
