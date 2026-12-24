using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Tracking.Common;

namespace Rawaq.Application.Features.Sales.Tracking.Commands.LookupTracking;

/// <summary>
/// Part 27 R10 and R11: finds the tracking key of an order by its number and the customer's phone (any common shape of the phone). A quote number (<c>Q-NNNN</c>) with the phone it was sent
/// with finds the quote's key, or its order's once converted (part 27 addendum). A malformed number or a phone under eight digits is
/// <c>Tracking.LookupInvalid</c>; no match, or a switched-off link, is <c>Tracking.NotFound</c>.
/// On a match the e-mail is kept when we have none, and the tracking link goes to it; an address we already have is never replaced (whoever knows the number and the phone must not redirect the messages),
/// and the answer does not tell which happened. The site always asks for the e-mail; a request without one still works.
/// </summary>
public sealed record LookupTrackingCommand(string? OrderNo, string? Phone, string? Email = null) : ICommand<TrackingLookupResponse>;
