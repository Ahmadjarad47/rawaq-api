using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Sessions.Common;

namespace Rawaq.Application.Features.Identity.Auth.Queries.GetMySessions;

/// <summary>The active sessions of the signed-in user, the current one flagged.</summary>
public sealed record GetMySessionsQuery : IQuery<IReadOnlyList<SessionResponse>>;
