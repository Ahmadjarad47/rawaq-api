using Rawaq.Domain.Operations;

namespace Rawaq.Api.Endpoints.Operations.Teams.Common;

/// <summary>The body of a create and an edit of a team: names, kind (<c>delivery</c> or <c>installation</c>), members (free-text names, at least one) and active. An edit replaces every member.</summary>
public sealed record TeamRequest(string? Name, string? NameEn, TeamKind? Kind, IReadOnlyList<string>? Members, bool? Active);
