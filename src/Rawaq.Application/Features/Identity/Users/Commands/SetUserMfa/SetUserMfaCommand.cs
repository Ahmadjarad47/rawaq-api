using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.SetUserMfa;

/// <summary>R23: the two-step verification flag only (no TOTP check in this part).</summary>
public sealed record SetUserMfaCommand(Guid Id, bool Enabled, uint ExpectedVersion) : ICommand<UserDetail>, ITransactionalCommand;
