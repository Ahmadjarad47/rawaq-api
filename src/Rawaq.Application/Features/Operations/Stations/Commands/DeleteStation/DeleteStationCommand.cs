using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Operations.Stations.Commands.DeleteStation;

/// <summary>R6: deletes a station (If-Match). Nothing refers to a station, so there is no usage check.</summary>
public sealed record DeleteStationCommand(Guid Id, uint ExpectedVersion) : ICommand;
