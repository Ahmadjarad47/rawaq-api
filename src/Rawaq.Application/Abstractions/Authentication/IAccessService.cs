using Rawaq.Domain.Identity;

namespace Rawaq.Application.Abstractions.Authentication;

/// <summary>
/// The current access of a user, cached (<c>perm:g{generation}:{userId}</c>, 10 minutes): the permission bitmask, the account
/// state and the forced-password flag. A user's own changes evict their entry (tag <c>users:{id}</c>); a role change bumps the
/// generation so every user's entry is dropped at once.
/// </summary>
public interface IAccessService
{
    /// <summary>Null when the user does not exist.</summary>
    ValueTask<UserAccess?> GetAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Drops every cached access entry (a role's permissions changed, a role was deleted or its members moved).</summary>
    Task BumpGenerationAsync(CancellationToken cancellationToken);

    /// <summary>The current generation (increases by one on every bump).</summary>
    Task<long> GetGenerationAsync(CancellationToken cancellationToken);
}

/// <summary>What the cache holds for a user. Permissions are never in the token: every request reads this. <c>MfaMissing</c>: two-step sign-in is mandatory for them and not linked yet.</summary>
public sealed record UserAccess(UInt128 Mask, UserStatus Status, bool MustChangePassword, bool Deleted, bool MfaMissing = false)
{
    /// <summary>R4: only an active, not archived account may use the API.</summary>
    public bool CanSignIn => !Deleted && Status == UserStatus.Active;

    public bool Has(string permission) => CanSignIn && PermissionMask.Has(Mask, permission);
}
