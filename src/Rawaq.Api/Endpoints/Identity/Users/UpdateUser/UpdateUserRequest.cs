namespace Rawaq.Api.Endpoints.Identity.Users.UpdateUser;

public sealed record UpdateUserRequest(
    string Name,
    string? NameEn,
    string Email,
    string? Phone,
    string? Department,
    string? JobTitle,
    Guid RoleId,
    string? Notes,
    string? AvatarColor);
