using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Common;

/// <summary>Turns teams (members loaded) into responses with the names of their linked users, read in one query for all of them.</summary>
internal static class TeamReader
{
    public static async Task<IReadOnlyList<TeamResponse>> ToResponsesAsync(IApplicationDbContext db, IReadOnlyList<Team> teams, CancellationToken cancellationToken)
    {
        var ids = teams.SelectMany(t => t.Members).Where(m => m.UserId is not null).Select(m => m.UserId!.Value).Distinct().ToList();
        var users = ids.Count == 0
            ? new Dictionary<Guid, (string Name, string NameEn)>()
            : (await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).Select(u => new { u.Id, u.Name, u.NameEn }).ToListAsync(cancellationToken))
                .ToDictionary(u => u.Id, u => (u.Name, u.NameEn));
        return [.. teams.Select(t => TeamResponse.From(t, users))];
    }

    public static async Task<TeamResponse> ToResponseAsync(IApplicationDbContext db, Team team, CancellationToken cancellationToken) =>
        (await ToResponsesAsync(db, [team], cancellationToken))[0];

    /// <summary>
    /// Part 16 R2, R3: checks the linked users exist (and are not deleted) and gives a linked member with no name the user's name. Null members stay null (the domain answers <c>Team.NoMembers</c>).
    /// </summary>
    public static async Task<(IReadOnlyList<TeamMemberDraft>? Members, bool UnknownUser)> ResolveMembersAsync(IApplicationDbContext db, IReadOnlyList<TeamMemberDraft>? members, CancellationToken cancellationToken)
    {
        if (members is null)
        {
            return (null, false);
        }

        var ids = members.Where(m => m?.UserId is not null).Select(m => m.UserId!.Value).Distinct().ToList();
        if (ids.Count == 0)
        {
            return (members, false);
        }

        var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id) && u.DeletedAt == null).Select(u => new { u.Id, u.Name }).ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);
        if (users.Count != ids.Count)
        {
            return (members, true);
        }

        return ([.. members.Select(m => m?.UserId is { } id && string.IsNullOrWhiteSpace(m.Name) ? m with { Name = users[id] } : m!)], false);
    }
}
