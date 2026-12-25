using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Auth.Common;

namespace Rawaq.Application.Features.Identity.Auth.Commands.RegenerateRecoveryCodes;

/// <summary>R23: ten new recovery codes; the old ones stop working. Not an ITransactionalCommand: a wrong password or code is a failure that must still be saved.</summary>
public sealed record RegenerateRecoveryCodesCommand(string Password, string Code) : ICommand<RecoveryCodesResponse>;
