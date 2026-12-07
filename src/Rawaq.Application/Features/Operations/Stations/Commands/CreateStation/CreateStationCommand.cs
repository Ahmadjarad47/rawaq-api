using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Stations.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Stations.Commands.CreateStation;

/// <summary>
/// R6: a new production station. The name and kind are required, the capacity is 1 to 1000 doors a day (<c>Station.InvalidCapacity</c>), <c>Active</c> defaults to true and <c>SortOrder</c> to the
/// position after the last station.
/// </summary>
public sealed record CreateStationCommand(string? Name, string? NameEn, StationKind? Kind, int? DoorsPerDay, bool? Active, int? SortOrder) : ICommand<StationResponse>;
