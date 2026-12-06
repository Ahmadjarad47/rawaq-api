using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Roles.Common;

namespace Rawaq.Application.Features.Identity.Roles.Commands.DuplicateRole;

/// <summary>R11: copies a role (name plus the copy suffix, never a system role).</summary>
public sealed record DuplicateRoleCommand(Guid Id) : ICommand<RoleResponse>, ITransactionalCommand;
