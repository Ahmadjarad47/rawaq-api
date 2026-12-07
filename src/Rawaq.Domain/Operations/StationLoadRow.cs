namespace Rawaq.Domain.Operations;

/// <summary>The load of one station over the requested days.</summary>
public sealed record StationLoadRow(Guid StationId, IReadOnlyList<DayLoad> Days);
