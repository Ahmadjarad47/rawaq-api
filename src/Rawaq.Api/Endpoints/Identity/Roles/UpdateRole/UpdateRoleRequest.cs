namespace Rawaq.Api.Endpoints.Identity.Roles.UpdateRole;

public sealed record UpdateRoleRequest(string Name, string? NameEn, string? Description, string Color, IReadOnlyList<string> Permissions);
