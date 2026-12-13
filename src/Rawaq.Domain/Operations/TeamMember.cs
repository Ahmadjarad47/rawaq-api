namespace Rawaq.Domain.Operations;

/// <summary>
/// A member of a team (<c>operations.team_members</c>): a free-text name at a position and, from part 16, the user account that is this person (optional; part 17 finds the jobs of a technician through it).
/// Change it only through the team.
/// </summary>
public sealed class TeamMember
{
    internal TeamMember(Guid teamId, int position, string name, Guid? userId)
    {
        TeamId = teamId;
        Position = (short)position;
        Name = name;
        UserId = userId;
    }

    private TeamMember()
    {
    }

    public Guid TeamId { get; private set; }

    /// <summary>The position in the list, from 1.</summary>
    public short Position { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Part 16: the user account of this member, or null for a person without one.</summary>
    public Guid? UserId { get; private set; }

    internal void Assign(string name, Guid? userId)
    {
        Name = name;
        UserId = userId;
    }
}
