using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.ActivateUser;

/// <summary>R18: suspended, locked or invited becomes active; the failure counter and the reason are cleared.</summary>
public sealed record ActivateUserCommand(Guid Id, uint ExpectedVersion) : ICommand<UserDetail>, ITransactionalCommand;
