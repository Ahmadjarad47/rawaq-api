using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Sessions.Common;

namespace Rawaq.Application.Features.Identity.Sessions.Commands.RevokeAllUserSessions;

/// <summary>Ends every session of a user except the one the caller is using; answers how many.</summary>
public sealed record RevokeAllUserSessionsCommand(Guid UserId) : ICommand<RevokedSessionsResponse>, ITransactionalCommand;
