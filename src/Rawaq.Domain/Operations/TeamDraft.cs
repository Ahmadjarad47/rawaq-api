namespace Rawaq.Domain.Operations;

/// <summary>
/// What a client sends for a team: the names, the kind, the members (a name and, from part 16, an optional user account) and whether it takes jobs. <c>Capacity</c> (part 16) is the jobs a day the team
/// takes; null keeps the current one (4 for a new team).
/// </summary>
public sealed record TeamDraft(string? Name, string? NameEn, TeamKind? Kind, IReadOnlyList<TeamMemberDraft>? Members, bool Active, int? Capacity = null)
{
    /// <summary>The members as plain names (no user accounts), the body of part 08.</summary>
    public TeamDraft(string? name, string? nameEn, TeamKind? kind, IReadOnlyList<string>? members, bool active)
        : this(name, nameEn, kind, members?.Select(m => new TeamMemberDraft(m, null)).ToList(), active)
    {
    }
}
