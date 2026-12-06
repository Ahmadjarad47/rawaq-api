using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.ResetUserPassword;

/// <summary>R15: a temporary password (returned once), a forced change, failures cleared, every session of the target ended.</summary>
public sealed record ResetUserPasswordCommand(Guid Id, uint ExpectedVersion) : ICommand<ResetPasswordResponse>, ITransactionalCommand;
