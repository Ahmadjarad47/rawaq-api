using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Auth.Common;

namespace Rawaq.Application.Features.Identity.Auth.Commands.ConfirmMfaSetup;

/// <summary>R23: proves the app works with its first code, switches two-step sign-in on and returns the recovery codes. The other sessions end.</summary>
public sealed record ConfirmMfaSetupCommand(string Code) : ICommand<RecoveryCodesResponse>, ITransactionalCommand;
