using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>
/// A delivery or installation team (<c>operations.teams</c>, spec 08): a name, a kind and the people in it (R13: at least one; free text, they are not users). The root of its members; a change to a
/// member is a change to the root (<see cref="Touch"/>). A team with jobs is stopped, not deleted.
/// </summary>
public sealed class Team : AuditableEntity
{
    public const int NameMaxLength = 80;
    public const int MaxMembers = 20;

    private readonly List<TeamMember> _members = [];

    private Team()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string? NameEn { get; private set; }

    public TeamKind Kind { get; private set; }

    public bool Active { get; private set; }

    public IReadOnlyCollection<TeamMember> Members => _members;

    /// <summary>R13: the names, the kind and the members (at least one, each named).</summary>
    public static Result Validate(TeamDraft d)
    {
        if (d.Name?.Trim().Length is not (> 0 and <= NameMaxLength) || (d.NameEn?.Trim().Length ?? 0) > NameMaxLength)
        {
            return TeamErrors.NameInvalid;
        }

        if (d.Kind is null || !Enum.IsDefined(d.Kind.Value))
        {
            return TeamErrors.KindInvalid;
        }

        var members = d.Members ?? [];
        if (members.Count == 0 || members.All(string.IsNullOrWhiteSpace))
        {
            return TeamErrors.NoMembers;
        }

        return members.Count > MaxMembers || members.Any(m => m?.Trim().Length is not (> 0 and <= NameMaxLength)) ? TeamErrors.MemberInvalid : Result.Success();
    }

    public static Result<Team> Create(TeamDraft draft)
    {
        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var team = new Team();
        team.Assign(draft);
        return team;
    }

    /// <summary>Replaces everything, the members included. Needs the members loaded.</summary>
    public Result Update(TeamDraft draft, DateTimeOffset at, Guid? by)
    {
        if (Validate(draft) is { IsFailure: true } invalid)
        {
            return invalid;
        }

        Assign(draft);
        Touch(at, by);
        return Result.Success();
    }

    /// <summary>Marks the root as changed although only the members moved (ETag, audit, events).</summary>
    public void Touch(DateTimeOffset at, Guid? by) => SetUpdated(at, by);

    private void Assign(TeamDraft d)
    {
        Name = d.Name!.Trim();
        NameEn = string.IsNullOrWhiteSpace(d.NameEn) ? null : d.NameEn.Trim();
        Kind = d.Kind!.Value;
        Active = d.Active;

        // The key is (team, position): the members that stay are renamed in place, the extra ones removed, so no remove and add of one key clash in the change tracker.
        var names = d.Members!.Select(m => m.Trim()).ToList();
        if (_members.Count > names.Count)
        {
            _members.RemoveRange(names.Count, _members.Count - names.Count);
        }

        for (var i = 0; i < names.Count; i++)
        {
            if (i < _members.Count)
            {
                _members[i].Rename(names[i]);
            }
            else
            {
                _members.Add(new TeamMember(Id, i + 1, names[i]));
            }
        }
    }
}
