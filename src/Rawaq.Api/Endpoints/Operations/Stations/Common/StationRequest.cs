using Rawaq.Domain.Operations;

namespace Rawaq.Api.Endpoints.Operations.Stations.Common;

/// <summary>The body of a create and an edit of a station: names, kind (<c>cutting</c>, <c>assembly</c>, <c>finishing</c>, <c>packing</c>), doors a day (1..1000), active and the optional position.</summary>
public sealed record StationRequest(string? Name, string? NameEn, StationKind? Kind, int? DoorsPerDay, bool? Active, int? SortOrder);
