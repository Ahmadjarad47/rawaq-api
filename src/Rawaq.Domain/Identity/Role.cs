using Rawaq.Domain.Common;

namespace Rawaq.Domain.Identity;

/// <summary>
/// A named set of permissions (<c>identity.roles</c>). The one system role (<c>owner</c>) always holds every permission and
/// cannot be deleted (R7); its code never changes (R6). Permission rows are children: change them through
/// <see cref="SetPermissions"/> and then <see cref="Touch"/> so the role's ETag and audit move with them.
/// </summary>
public sealed class Role : AuditableEntity
{
    public const int NameMaxLength = 60;
    public const int DescriptionMaxLength = 200;
    public const string DuplicateSuffix = " (نسخة)";

    private readonly List<RolePermission> _permissions = [];

    private Role()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public string Color { get; private set; } = string.Empty;

    /// <summary>The system role: not deletable, permissions fixed (all of them).</summary>
    public bool IsSystem { get; private set; }

    public IReadOnlyCollection<RolePermission> Permissions => _permissions;

    /// <summary>The permission keys the role stores, in bit order.</summary>
    public IReadOnlyList<string> PermissionKeys =>
        [.. _permissions.Select(p => p.Permission).OrderBy(BitOrLast)];

    /// <summary>Everything the role grants as a bitmask (the system role: all 102 bits, whatever is stored).</summary>
    public UInt128 Mask => IsSystem ? PermissionMask.Full : PermissionMask.From(_permissions.Select(p => p.Permission));

    public static Role Create(
        string code, string name, string nameEn, string description, string color, IEnumerable<string> permissions, bool isSystem = false)
    {
        var role = new Role { Code = code, IsSystem = isSystem };
        role.UpdateDetails(name, nameEn, description, color);
        foreach (var key in permissions.Distinct(StringComparer.Ordinal).Where(Identity.Permissions.IsKnown))
        {
            role._permissions.Add(new RolePermission(role.Id, key));
        }

        return role;
    }

    /// <summary>Name, English name, description and colour: editable on every role, the system role included (R7).</summary>
    public void UpdateDetails(string name, string nameEn, string description, string color)
    {
        Name = name.Trim();
        NameEn = nameEn.Trim();
        Description = description.Trim();
        Color = color.Trim();
    }

    /// <summary>
    /// Replaces the stored permissions (R7: the system role only accepts the full set). Unknown keys are ignored.
    /// Call <see cref="Touch"/> afterwards so the role itself counts as changed.
    /// </summary>
    public Result SetPermissions(IEnumerable<string> keys)
    {
        var wanted = keys.Where(Identity.Permissions.IsKnown).ToHashSet(StringComparer.Ordinal);
        if (IsSystem && wanted.Count != Identity.Permissions.All.Count)
        {
            return RoleErrors.SystemRoleLocked;
        }

        _permissions.RemoveAll(p => !wanted.Contains(p.Permission));
        var held = _permissions.Select(p => p.Permission).ToHashSet(StringComparer.Ordinal);
        foreach (var key in wanted.Where(k => !held.Contains(k)))
        {
            _permissions.Add(new RolePermission(Id, key));
        }

        return Result.Success();
    }

    /// <summary>R7.</summary>
    public Result EnsureDeletable() => IsSystem ? RoleErrors.SystemRoleLocked : Result.Success();

    /// <summary>A copy for "duplicate": same details and permissions, never a system role.</summary>
    public Role Duplicate(string code, string name) =>
        Create(code, name, NameEn, Description, Color, PermissionKeys);

    /// <summary>Marks the role as changed even though only its child rows moved (ETag, audit, events).</summary>
    public void Touch(DateTimeOffset at, Guid? by) => SetUpdated(at, by);

    private static int BitOrLast(string key) => Identity.Permissions.TryBitOf(key, out var bit) ? bit : int.MaxValue;
}
