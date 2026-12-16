namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>What the public tracking page follows (part 27 addendum): a quote request still waiting for sales, or the order made from it.</summary>
public enum PublicTrackingPhase
{
    Order,
    Quote,
}
