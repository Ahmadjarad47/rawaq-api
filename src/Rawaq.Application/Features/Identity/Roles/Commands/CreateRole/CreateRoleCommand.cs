using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Roles.Common;

namespace Rawaq.Application.Features.Identity.Roles.Commands.CreateRole;

/// <summary>R6, R11: creates a role; the code is made from the English name and never changes.</summary>
public sealed record CreateRoleCommand(string Name, string? NameEn, string? Description, string Color, IReadOnlyList<string> Permissions)
    : ICommand<RoleResponse>, ITransactionalCommand;
