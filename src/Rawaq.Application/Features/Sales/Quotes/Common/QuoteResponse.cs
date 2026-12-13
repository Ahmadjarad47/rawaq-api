using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>
/// One quote with its lines, for the detail screen and after a status change. <c>Order</c> is the order the quote became (null until the
/// conversion, built with part 06). <c>Survey</c> is the site survey of a <c>survey</c> quote (spec 21), null otherwise. Spec 22: the validity, the follow-up and the contact
/// dates, <c>Expired</c> (open and past its validity, derived), the reason of a loss and the messages sent to the customer about the quote (the detail only; empty elsewhere).
/// </summary>
public sealed record QuoteResponse(
    Guid Id,
    string No,
    string CustomerName,
    string Phone,
    string? Email,
    string? City,
    string? Notes,
    QuoteSource Source,
    QuoteStatus Status,
    DateOnly? Eta,
    decimal Total,
    int DoorCount,
    Guid? OrderId,
    QuoteOrderRef? Order,
    QuoteSurveyRef? Survey,
    DateTimeOffset StatusChangedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<QuoteLineResponse> Lines,
    DateOnly ValidUntil,
    DateOnly? FollowUpAt,
    DateTimeOffset? LastContactAt,
    bool Expired,
    string? LostReason,
    string? LostNote,
    int RemindersSent,
    IReadOnlyList<QuoteMessageRef> Messages,
    uint Version);
