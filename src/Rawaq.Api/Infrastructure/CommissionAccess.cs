using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Infrastructure;

/// <summary>Part 24: whether the caller may see the commission figures (accounting.view on top of the permission of the screen).</summary>
internal static class CommissionAccess
{
    public static async Task<bool> CanSeeAsync(IUserContext user, IPermissionResolver permissions, CancellationToken cancellationToken) =>
        user.UserId is { } id && await permissions.HasPermissionAsync(id, Permissions.AccountingView, cancellationToken);
}
