namespace Rawaq.Domain.Operations;

/// <summary>One station on one day: the doors planned (one decimal), the capacity (0 for a stopped station), whether it is over and the percentage (at most 100).</summary>
public sealed record DayLoad(DateOnly Date, decimal Planned, int Capacity, bool Over, int Pct);
