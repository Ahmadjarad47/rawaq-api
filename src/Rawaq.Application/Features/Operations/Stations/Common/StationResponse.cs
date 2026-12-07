using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Stations.Common;

/// <summary>A production station. <c>Version</c> is the ETag.</summary>
public sealed record StationResponse(Guid Id, string Name, string? NameEn, StationKind Kind, int DoorsPerDay, bool Active, int SortOrder, uint Version)
{
    public static StationResponse From(Station s) => new(s.Id, s.Name, s.NameEn, s.Kind, s.DoorsPerDay, s.Active, s.SortOrder, s.Version);
}
