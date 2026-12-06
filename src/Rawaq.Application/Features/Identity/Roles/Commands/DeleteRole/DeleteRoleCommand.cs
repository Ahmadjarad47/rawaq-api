using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Identity.Roles.Commands.DeleteRole;

/// <summary>R7, R8: deletes a role; members move to <c>ReassignTo</c> in the same transaction (required when there are members).</summary>
public sealed record DeleteRoleCommand(Guid Id, Guid? ReassignTo, uint ExpectedVersion) : ICommand, ITransactionalCommand;
