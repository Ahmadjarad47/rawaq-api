using Rawaq.Application.Features.Aftersales.Public.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>
/// What the anonymous tracking page reads (part 27 section 5.1): the order number, the customer's first name, the state and stage, the dated timeline, the promised date, the next visit, the door summary, the
/// payment state and remaining amount (when the settings allow), after the installation the door pages and the pending review, the company name and contact. <see cref="Phase"/> <c>quote</c>: a request still
/// waiting for sales (the number is the quote's, the stage is <see cref="QuoteTrackingPage.ReviewStage"/>, no visit, payment or doors). Nothing else (R3): no full name, no customer phone,
/// no site, no notes, no prices or totals, no internal ids but the public catalog product id.
/// </summary>
public sealed record PublicTrackingResponse(
    string OrderNo,
    string FirstName,
    PublicTrackingState State,
    int Stage,
    string StageKey,
    DateOnly OrderedOn,
    DateOnly PromisedOn,
    IReadOnlyList<TrackingStep> Timeline,
    PublicTrackingVisit? NextVisit,
    int DoorCount,
    IReadOnlyList<PublicTrackingLine> Lines,
    PublicTrackingPayment? Payment,
    IReadOnlyList<PublicTrackingDoor> Doors,
    string? ReviewToken,
    PublicTrackingCompany Company,
    PublicDoorContact Contact,
    DateTimeOffset UpdatedAt,
    PublicTrackingPhase Phase = PublicTrackingPhase.Order);
