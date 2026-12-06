using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Common;

/// <summary>The list filters, shared by the users list and the CSV export.</summary>
public sealed record UserFilter(string? Q, Guid? RoleId, UserStatus? Status, string? Department, string? Sort)
{
    public static readonly IReadOnlyList<string> SortFields = ["name", "role", "status", "lastLogin", "createdAt"];

    public static bool IsValidSort(string? sort) =>
        string.IsNullOrEmpty(sort) || SortFields.Contains(sort.TrimStart('-'), StringComparer.Ordinal);
}
