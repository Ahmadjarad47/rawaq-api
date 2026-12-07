using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Teams.Common;

/// <summary>A delivery or installation team with its members (names in order). <c>Version</c> is the ETag.</summary>
public sealed record TeamResponse(Guid Id, string Name, string? NameEn, TeamKind Kind, IReadOnlyList<string> Members, bool Active, uint Version)
{
    /// <summary>Needs the members loaded.</summary>
    public static TeamResponse From(Team t) => new(t.Id, t.Name, t.NameEn, t.Kind, [.. t.Members.OrderBy(m => m.Position).Select(m => m.Name)], t.Active, t.Version);
}
