using Microsoft.AspNetCore.Authorization;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>One permission key (<c>users.view</c>) the signed-in user must hold; used as <c>.RequireAuthorization("users.view")</c>.</summary>
public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}
