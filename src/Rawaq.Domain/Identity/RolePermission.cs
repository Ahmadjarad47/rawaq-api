namespace Rawaq.Domain.Identity;

/// <summary>One permission held by a role (<c>identity.role_permissions</c>). A child row: changing it touches the role.</summary>
public sealed class RolePermission
{
    private RolePermission()
    {
    }

    internal RolePermission(Guid roleId, string permission)
    {
        RoleId = roleId;
        Permission = permission;
    }

    public Guid RoleId { get; private set; }

    public string Permission { get; private set; } = string.Empty;
}
