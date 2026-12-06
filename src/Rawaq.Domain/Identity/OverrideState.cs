namespace Rawaq.Domain.Identity;

/// <summary>A per-user permission exception: follow the role, add the permission, or take it away.</summary>
public enum OverrideState
{
    Inherit = 0,
    Allow = 1,
    Deny = 2,
}
