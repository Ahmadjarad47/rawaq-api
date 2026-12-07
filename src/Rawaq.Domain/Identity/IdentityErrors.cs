using Rawaq.Domain.Common;

namespace Rawaq.Domain.Identity;

/// <summary>Cross-cutting identity errors.</summary>
public static class IdentityErrors
{
    /// <summary>A rule inside a handler needs a permission the endpoint policy could not express (for example changing a role needs users.approve).</summary>
    public static readonly Error Forbidden = Error.Forbidden("Auth.Forbidden", "ليست لديك صلاحية لهذه العملية.");

    /// <summary>R24. Managing another user needs holding every permission they hold; only an owner manages an owner.</summary>
    public static readonly Error CannotManageUser = Error.Forbidden(
        "Identity.CannotManageUser", "لا يمكنك إدارة مستخدم تملك صلاحيات أكثر منك.");

    /// <summary>R11. Nobody grants a permission they do not hold themselves (the system role holds all of them).</summary>
    public static Error BeyondOwnPermissions(IReadOnlyList<string> missing) =>
        Error.Forbidden("Identity.BeyondOwnPermissions", "لا يمكنك منح صلاحيات لا تملكها أنت.")
            .WithExtension("permissions", missing);
}
