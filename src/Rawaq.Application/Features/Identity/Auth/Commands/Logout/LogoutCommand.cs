using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Identity.Auth.Commands.Logout;

/// <summary>Ends the current session (reason <c>logout</c>); the API also clears the cookie.</summary>
public sealed record LogoutCommand : ICommand, ITransactionalCommand;
