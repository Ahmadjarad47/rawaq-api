using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>
/// A delivery or installation team (<c>operations.teams</c>, spec 08): a name, a kind and the people in it (R13: at least one, each named). Part 16 adds the jobs a day it takes (a warning on the
/// calendar, never a block) and links a member to a user account when the person has one. The root of its members; a change to a member is a change to the root (<see cref="Touch"/>). A team with jobs
/// is stopped, not deleted.
/// </summary>
public sealed class Team : AuditableEntity
{
    public const int NameMaxLength = 80;
    public const int MaxMembers = 20;
    public const int MinCapacity = 1;
    public const int MaxCapacity = 20;
    public const int DefaultCapacity = 4;

    private readonly List<TeamMember> _members = [];

    private Team()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string? NameEn { get; private set; }

    public TeamKind Kind { get; private set; }

    public bool Active { get; private set; }

    /// <summary>Part 16 R1: the jobs and service visits a day the team takes; more is shown as over-booked.</summary>
    public short DailyCapacity { get; private set; } = DefaultCapacity;

    public IReadOnlyCollection<TeamMember> Members => _members;

    /// <summary>R13 and part 16 R1, R4: the names, the kind, the capacity and the members (at least one, each named, a user at most once).</summary>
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

        if (d.Capacity is < MinCapacity or > MaxCapacity)
        {
            return TeamErrors.CapacityInvalid;
        }

        var members = d.Members ?? [];
        if (members.Count == 0 || members.All(m => string.IsNullOrWhiteSpace(m?.Name)))
        {
            return TeamErrors.NoMembers;
        }

        if (members.Count > MaxMembers || members.Any(m => m?.Name?.Trim().Length is not (> 0 and <= NameMaxLength)))
        {
            return TeamErrors.MemberInvalid;
        }

        var users = members.Where(m => m.UserId is not null).Select(m => m.UserId!.Value).ToList();
        return users.Count != users.Distinct().Count() ? TeamErrors.UserDuplicate : Result.Success();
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
        if (d.Capacity is { } capacity)
        {
            DailyCapacity = (short)capacity;
        }

        // The key is (team, position): the members that stay are rewritten in place, the extra ones removed, so no remove and add of one key clash in the change tracker.
        var members = d.Members!.Select(m => (Name: m.Name!.Trim(), m.UserId)).ToList();
        if (_members.Count > members.Count)
        {
            _members.RemoveRange(members.Count, _members.Count - members.Count);
        }

        for (var i = 0; i < members.Count; i++)
        {
            if (i < _members.Count)
            {
                _members[i].Assign(members[i].Name, members[i].UserId);
            }
            else
            {
                _members.Add(new TeamMember(Id, i + 1, members[i].Name, members[i].UserId));
            }
        }
    }
}
