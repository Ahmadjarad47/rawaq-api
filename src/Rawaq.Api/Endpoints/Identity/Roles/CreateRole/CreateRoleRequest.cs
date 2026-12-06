namespace Rawaq.Api.Endpoints.Identity.Roles.CreateRole;

/// <summary><c>permissions</c> are keys like <c>orders.view</c>; the role code is made from <c>nameEn</c>.</summary>
public sealed record CreateRoleRequest(string Name, string? NameEn, string? Description, string Color, IReadOnlyList<string> Permissions);
