using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>Part 27 R6: the next booked visit: delivery or installation, the day, the half-day, whether the team is on the way, and the team name only (no members, no notes, no address).</summary>
public sealed record PublicTrackingVisit(TeamKind Kind, DateOnly Date, JobWindow Window, JobStatus Status, string TeamName, string? TeamNameEn);
