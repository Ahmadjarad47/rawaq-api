namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>Where the order stands as the public tracking page says it (part 27 section 5.1): in the works, installed and done, or cancelled.</summary>
public enum PublicTrackingState
{
    Active,
    Completed,
    Cancelled,
}
