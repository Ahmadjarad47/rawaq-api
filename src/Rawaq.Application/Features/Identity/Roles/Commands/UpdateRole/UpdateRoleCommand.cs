using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Roles.Common;

namespace Rawaq.Application.Features.Identity.Roles.Commands.UpdateRole;

/// <summary>R6, R7, R11: edits a role. Only permissions the caller does not already hold must be within the caller own permissions.</summary>
public sealed record UpdateRoleCommand(
    Guid Id, string Name, string? NameEn, string? Description, string Color, IReadOnlyList<string> Permissions, uint ExpectedVersion)
    : ICommand<RoleResponse>, ITransactionalCommand;
