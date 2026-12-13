namespace Rawaq.Domain.Sales;

/// <summary>Where a step of the tracking timeline stands (part 27 R5): passed, the one the order is at, or still ahead.</summary>
public enum TrackingStepStatus
{
    Done,
    Current,
    Upcoming,
}
