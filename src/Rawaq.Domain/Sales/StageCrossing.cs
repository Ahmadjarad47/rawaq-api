namespace Rawaq.Domain.Sales;

/// <summary>A stage change as the tracking timeline reads it (part 27): from, to and the Kuwait day it happened.</summary>
public sealed record StageCrossing(int From, int To, DateOnly On);
