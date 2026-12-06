using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;

namespace Rawaq.Application.Features.Identity.Users.Commands.UpdateUser;

/// <summary>Edits a user. Changing the role also needs <c>users.approve</c> (R11) and is guarded by R9 and R10.</summary>
public sealed record UpdateUserCommand(
    Guid Id,
    string Name,
    string? NameEn,
    string Email,
    string? Phone,
    string? Department,
    string? JobTitle,
    Guid RoleId,
    string? Notes,
    string? AvatarColor,
    uint ExpectedVersion) : ICommand<UserDetail>, ITransactionalCommand;
