using Rawaq.Domain.Operations;

namespace Rawaq.Api.Endpoints.Operations.Teams.Common;

/// <summary>
/// The body of a create and an edit of a team: names, kind (<c>delivery</c> or <c>installation</c>), the jobs a day it takes (part 16, 1 to 20), members (at least one: a name, or
/// <c>{ name?, userId? }</c> to link a user account) and active. An edit replaces every member.
/// </summary>
public sealed record TeamRequest(string? Name, string? NameEn, TeamKind? Kind, IReadOnlyList<TeamMemberInput?>? Members, bool? Active, int? Capacity = null)
{
    public IReadOnlyList<TeamMemberDraft>? MemberDrafts => Members?.Select(m => new TeamMemberDraft(m?.Name, m?.UserId)).ToList();
}
