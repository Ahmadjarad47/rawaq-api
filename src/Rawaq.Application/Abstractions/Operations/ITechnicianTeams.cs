namespace Rawaq.Application.Abstractions.Operations;

/// <summary>
/// Spec 16 section 2.5, the contract of the technician app (part 17): the teams a user works in. A job is the technician's when its team is one of these, and a service visit (spec 19, scheduled or done) when
/// its team is. Only active teams count; a member is the technician through <c>team_members.user_id</c>.
/// </summary>
public interface ITechnicianTeams
{
    /// <summary>The ids of the active teams that have <paramref name="userId"/> as a member (empty when none).</summary>
    Task<IReadOnlyList<Guid>> TeamIdsAsync(Guid userId, CancellationToken cancellationToken);
}
