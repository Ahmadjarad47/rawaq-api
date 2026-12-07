using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Stations.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Stations.Commands.UpdateStation;

/// <summary>R6: replaces the name, kind, capacity, active flag and (when sent) the position of a station (If-Match).</summary>
public sealed record UpdateStationCommand(Guid Id, string? Name, string? NameEn, StationKind? Kind, int? DoorsPerDay, bool? Active, int? SortOrder, uint ExpectedVersion) : ICommand<StationResponse>;
