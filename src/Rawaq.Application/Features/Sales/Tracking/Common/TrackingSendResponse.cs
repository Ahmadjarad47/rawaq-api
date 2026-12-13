namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>Part 27 R18: the link message that was queued (or the one already queued today, <c>Duplicate</c>), its channel and the ready wa.me link for the manual channel.</summary>
public sealed record TrackingSendResponse(Guid MessageId, string Channel, string? WaLink, bool Duplicate);
