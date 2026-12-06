using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Identity.Sessions.Commands.RevokeSession;

/// <summary>R20: an administrator ends one session (never their own current one).</summary>
public sealed record RevokeSessionCommand(Guid SessionId) : ICommand, ITransactionalCommand;
