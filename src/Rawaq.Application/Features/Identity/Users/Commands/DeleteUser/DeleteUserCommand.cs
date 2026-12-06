using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Identity.Users.Commands.DeleteUser;

/// <summary>Archives a user (hidden from lists, cannot sign in, the e-mail is free again) and ends their sessions; R9, R10.</summary>
public sealed record DeleteUserCommand(Guid Id, uint ExpectedVersion) : ICommand, ITransactionalCommand;
