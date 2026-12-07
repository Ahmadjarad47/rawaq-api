using Rawaq.Application.Features.Operations.Stations.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Production.Common;

/// <summary>One station with its planned doors against its capacity on each day.</summary>
public sealed record StationLoadResponse(StationResponse Station, IReadOnlyList<DayLoad> Days);
