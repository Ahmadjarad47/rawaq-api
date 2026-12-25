using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Identity.Auth.Commands.StartMfaSetup;

/// <summary>R23: a new secret to scan with the authenticator app. When one is already linked (moving to another phone) its code is needed too. Not an ITransactionalCommand: a wrong password or code is a failure that must still be saved.</summary>
public sealed record StartMfaSetupCommand(string Password, string? Code) : ICommand<MfaSetupResponse>;
