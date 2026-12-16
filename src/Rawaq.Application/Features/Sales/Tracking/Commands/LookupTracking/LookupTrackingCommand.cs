using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Tracking.Common;

namespace Rawaq.Application.Features.Sales.Tracking.Commands.LookupTracking;

/// <summary>
/// Part 27 R10 and R11: finds the tracking key of an order by its number and the customer's phone (any common shape of the phone). A quote number (<c>Q-NNNN</c>) with the phone it was sent
/// with finds the quote's key, or its order's once converted (part 27 addendum). A malformed number or a phone under eight digits is
/// <c>Tracking.LookupInvalid</c>; no match, or a switched-off link, is <c>Tracking.NotFound</c>. Changes nothing (a command only because it is a POST with a body).
/// </summary>
public sealed record LookupTrackingCommand(string? OrderNo, string? Phone) : ICommand<TrackingLookupResponse>;
