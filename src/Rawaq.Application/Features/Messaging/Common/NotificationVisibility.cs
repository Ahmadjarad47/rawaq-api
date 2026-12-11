using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Common;

/// <summary>R4: a user sees a notification aimed at them, or at a permission they hold <em>now</em> (checked at read time, never copied per user).</summary>
internal sealed class NotificationVisibility(IUserContext user, IAccessService access, IClock clock)
{
    /// <summary>The current user and the permission keys they hold; null for an anonymous caller.</summary>
    public async Task<ViewerScope?> ScopeAsync(CancellationToken cancellationToken)
    {
        if (user.UserId is not { } userId || await access.GetAsync(userId, cancellationToken) is not { CanSignIn: true } granted)
        {
            return null;
        }

        return new ViewerScope(userId, [.. PermissionMask.Keys(granted.Mask)]);
    }

    /// <summary>The notifications of the scope that have not expired.</summary>
    public IQueryable<Notification> Visible(IQueryable<Notification> notifications, ViewerScope scope)
    {
        var now = clock.UtcNow;
        var (userId, keys) = (scope.UserId, scope.Permissions);
        return notifications.Where(n => n.ExpiresAt > now && (n.AudienceUserId == userId || (n.AudiencePermission != null && keys.Contains(n.AudiencePermission))));
    }
}

/// <summary>Who is reading and what they may see.</summary>
internal sealed record ViewerScope(Guid UserId, string[] Permissions);
