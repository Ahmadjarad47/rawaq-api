using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.CreateUser;

/// <summary>Creates a user (active, or invited when <c>Invite</c>) with a generated temporary password; R3, R11.</summary>
public sealed record CreateUserCommand(
    string Name,
    string? NameEn,
    string Email,
    string? Phone,
    string? Department,
    string? JobTitle,
    Guid RoleId,
    string? Notes,
    string? AvatarColor,
    bool Invite) : ICommand<CreatedUserResponse>, ITransactionalCommand;
