namespace Rawaq.Infrastructure.Persistence.Numbering;

/// <summary>A row of <c>numbering.counters</c>: the last number issued for (scope, year); year 0 = never resets.</summary>
public sealed class NumberCounter
{
    public required string Scope { get; init; }

    public short Year { get; init; }

    public long Value { get; set; }
}
