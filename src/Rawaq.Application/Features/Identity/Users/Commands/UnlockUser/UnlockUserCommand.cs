using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.UnlockUser;

/// <summary>R17: unlocks a locked account (active again, failures cleared).</summary>
public sealed record UnlockUserCommand(Guid Id, uint ExpectedVersion) : ICommand<UserDetail>, ITransactionalCommand;
