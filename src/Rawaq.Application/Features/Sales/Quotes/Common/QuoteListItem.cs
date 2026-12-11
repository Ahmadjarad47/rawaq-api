using System.Text.Json.Serialization;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>
/// A quote row of the admin list. <c>Survey</c> is the site survey of a <c>survey</c> quote (spec 21), null otherwise; it is built from the two flat columns the query reads, which stay out of the JSON.
/// Spec 22: the validity, the follow-up and last contact, <c>Expired</c> (open and past its validity on the day the list was read), the loss reason and the reminders sent.
/// </summary>
public sealed record QuoteListItem(
    Guid Id,
    string No,
    string CustomerName,
    string Phone,
    string? City,
    QuoteSource Source,
    int DoorCount,
    decimal Total,
    DateOnly? Eta,
    QuoteStatus Status,
    DateTimeOffset CreatedAt,
    Guid? OrderId,
    [property: JsonIgnore] Guid? SurveyId,
    [property: JsonIgnore] string? SurveyNo,
    DateOnly ValidUntil,
    DateOnly? FollowUpAt,
    DateTimeOffset? LastContactAt,
    bool Expired,
    string? LostReason,
    int RemindersSent,
    uint Version)
{
    public QuoteSurveyRef? Survey => SurveyId is { } id && SurveyNo is not null ? new QuoteSurveyRef(id, SurveyNo) : null;
}
