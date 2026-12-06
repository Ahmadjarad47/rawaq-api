using Rawaq.Application.Abstractions.Authentication;

namespace Rawaq.Infrastructure.Authentication;

/// <summary>
/// The real <see cref="IPermissionResolver"/>: one bit test on the cached access of the user. A user who is suspended, locked
/// or archived holds nothing, so the SSE broker also stops sending them events.
/// </summary>
public sealed class AccessPermissionResolver(IAccessService access) : IPermissionResolver
{
    public async ValueTask<bool> HasPermissionAsync(Guid userId, string permission, CancellationToken cancellationToken) =>
        (await access.GetAsync(userId, cancellationToken))?.Has(permission) == true;
}
