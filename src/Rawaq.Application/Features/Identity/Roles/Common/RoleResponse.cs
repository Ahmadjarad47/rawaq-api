namespace Rawaq.Application.Features.Identity.Roles.Common;

/// <summary>A role with its permission keys and how many (not archived) users hold it. <c>System</c> replaces the old <c>id === 'owner'</c> test.</summary>
public sealed record RoleResponse(
    Guid Id,
    string Code,
    string Name,
    string NameEn,
    string Description,
    string Color,
    bool System,
    IReadOnlyList<string> Permissions,
    int MemberCount,
    uint Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
