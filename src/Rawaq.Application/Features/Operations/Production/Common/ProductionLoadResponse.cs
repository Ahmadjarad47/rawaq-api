namespace Rawaq.Application.Features.Operations.Production.Common;

/// <summary>The production load (spec 08 R4): the capacity of the line, the working days shown and the load of each station on them.</summary>
public sealed record ProductionLoadResponse(int Capacity, IReadOnlyList<DateOnly> Days, IReadOnlyList<StationLoadResponse> Stations);
