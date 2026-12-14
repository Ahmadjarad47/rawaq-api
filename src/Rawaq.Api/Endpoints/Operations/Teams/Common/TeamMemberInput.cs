using System.Text.Json.Serialization;

namespace Rawaq.Api.Endpoints.Operations.Teams.Common;

/// <summary>One member in a team body (spec 16 R2): a plain name (the body of part 08) or <c>{ name?, userId? }</c>.</summary>
[JsonConverter(typeof(TeamMemberInputConverter))]
public sealed record TeamMemberInput(string? Name, Guid? UserId);
