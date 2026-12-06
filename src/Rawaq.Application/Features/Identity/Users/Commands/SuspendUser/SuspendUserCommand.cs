using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.SuspendUser;

/// <summary>R19: suspends the account with a reason (1 to 200 characters) and ends all of its sessions; R9, R10.</summary>
public sealed record SuspendUserCommand(Guid Id, string Reason, uint ExpectedVersion) : ICommand<UserDetail>, ITransactionalCommand;
