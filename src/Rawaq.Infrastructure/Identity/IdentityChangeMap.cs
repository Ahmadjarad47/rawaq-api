using Rawaq.Application.Abstractions.Events;
using Rawaq.Domain.Identity;

namespace Rawaq.Infrastructure.Identity;

/// <summary>
/// Part 01 topics and tags: <c>users</c>, <c>roles</c>, <c>sessions</c> (all broadcast to <c>users.view</c>). Only the roots are
/// mapped: the permission and exception rows are children, and changing them touches the role or user (see
/// <c>Role.Touch</c>, <c>User.Touch</c>), so the event is one <c>updated</c> for the root rather than a child <c>created</c>.
/// </summary>
public sealed class IdentityChangeMap : ChangeMap
{
    public IdentityChangeMap()
    {
        Map<User>("users", e => e.Id);
        Map<Role>("roles", e => e.Id);
        Map<Session>("sessions", e => e.Id);
    }
}
