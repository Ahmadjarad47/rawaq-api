using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Common;

/// <summary>
/// A delivery or installation team with its members (names in order). Part 16 adds the jobs a day it takes (<c>Capacity</c>) and the members with their user links (<c>MemberDetails</c>); <c>Members</c>
/// stays the plain names. <c>Version</c> is the ETag.
/// </summary>
public sealed record TeamResponse(Guid Id, string Name, string? NameEn, TeamKind Kind, IReadOnlyList<string> Members, bool Active, uint Version, int Capacity, IReadOnlyList<TeamMemberResponse> MemberDetails)
{
    /// <summary>Needs the members loaded; <paramref name="users"/> holds the names of the linked users (a missing one leaves the names null).</summary>
    public static TeamResponse From(Team t, IReadOnlyDictionary<Guid, (string Name, string NameEn)> users)
    {
        var members = t.Members.OrderBy(m => m.Position).ToList();
        return new(
            t.Id,
            t.Name,
            t.NameEn,
            t.Kind,
            [.. members.Select(m => m.Name)],
            t.Active,
            t.Version,
            t.DailyCapacity,
            [.. members.Select(m => new TeamMemberResponse(
                m.Position,
                m.Name,
                m.UserId,
                m.UserId is { } u && users.TryGetValue(u, out var user) ? user.Name : null,
                m.UserId is { } v && users.TryGetValue(v, out var userEn) ? userEn.NameEn : null))]);
    }
}
