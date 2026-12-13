namespace Rawaq.Domain.Sales;

/// <summary>One step of the public tracking timeline (part 27 R5): the stage, its key, where it stands and the day it was reached (null when not reached yet or passed in a jump).</summary>
public sealed record TrackingStep(int Stage, string Key, TrackingStepStatus Status, DateOnly? On);
