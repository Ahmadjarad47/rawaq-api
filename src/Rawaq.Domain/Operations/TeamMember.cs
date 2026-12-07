namespace Rawaq.Domain.Operations;

/// <summary>A member of a team (<c>operations.team_members</c>): a free-text name at a position. Change it only through the team.</summary>
public sealed class TeamMember
{
    internal TeamMember(Guid teamId, int position, string name)
    {
        TeamId = teamId;
        Position = (short)position;
        Name = name;
    }

    private TeamMember()
    {
    }

    public Guid TeamId { get; private set; }

    /// <summary>The position in the list, from 1.</summary>
    public short Position { get; private set; }

    public string Name { get; private set; } = string.Empty;

    internal void Rename(string name) => Name = name;
}
