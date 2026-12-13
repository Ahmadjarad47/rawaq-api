namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>
/// The tracking state of an order for the office (part 27 section 5): whether the link works, the link itself (null when switched off), the tracking messages queued for the order (newest first) and the version of
/// the order (the ETag the switch-off and new-link calls need).
/// </summary>
public sealed record OrderTrackingResponse(bool Active, string? Url, IReadOnlyList<TrackingMessageItem> Messages, uint Version);
