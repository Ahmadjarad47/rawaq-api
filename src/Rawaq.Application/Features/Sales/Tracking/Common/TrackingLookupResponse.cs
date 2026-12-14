namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>Part 27 R11: the tracking key of the order that matched the number and the phone; the page goes to <c>/track/{token}</c>.</summary>
public sealed record TrackingLookupResponse(string Token);
