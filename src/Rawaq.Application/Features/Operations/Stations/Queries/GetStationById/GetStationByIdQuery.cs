using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Stations.Common;

namespace Rawaq.Application.Features.Operations.Stations.Queries.GetStationById;

/// <summary>One station with its version (the ETag).</summary>
public sealed record GetStationByIdQuery(Guid Id) : IQuery<StationResponse>;
