namespace Rawaq.Domain.Identity;

/// <summary>A stored per-user exception (<c>identity.user_permission_overrides</c>): <c>Allow</c> true adds, false removes.</summary>
public sealed class UserPermissionOverride
{
    private UserPermissionOverride()
    {
    }

    internal UserPermissionOverride(Guid userId, string permission, bool allow)
    {
        UserId = userId;
        Permission = permission;
        Allow = allow;
    }

    public Guid UserId { get; private set; }

    public string Permission { get; private set; } = string.Empty;

    public bool Allow { get; private set; }

    internal void Set(bool allow) => Allow = allow;
}
