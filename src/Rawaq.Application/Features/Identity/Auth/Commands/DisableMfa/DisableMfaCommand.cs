using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Identity.Auth.Commands.DisableMfa;

/// <summary>R23: the user unlinks their app; refused for the accounts that must have it. Not an ITransactionalCommand: a wrong password or code is a failure that must still be saved.</summary>
public sealed record DisableMfaCommand(string Password, string Code) : ICommand;
