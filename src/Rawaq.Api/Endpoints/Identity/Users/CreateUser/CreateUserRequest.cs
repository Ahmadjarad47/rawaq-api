namespace Rawaq.Api.Endpoints.Identity.Users.CreateUser;

/// <summary><c>invite</c> true creates an <c>invited</c> account, false an <c>active</c> one; either way the password is temporary.</summary>
public sealed record CreateUserRequest(
    string Name,
    string? NameEn,
    string Email,
    string? Phone,
    string? Department,
    string? JobTitle,
    Guid RoleId,
    string? Notes,
    string? AvatarColor,
    bool Invite);
