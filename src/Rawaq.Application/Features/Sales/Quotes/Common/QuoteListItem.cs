using System.Text.Json.Serialization;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Quotes.Common;

/// <summary>
/// A quote row of the admin list. <c>Survey</c> is the site survey of a <c>survey</c> quote (spec 21), null otherwise; it is built from the two flat columns the query reads, which stay out of the JSON.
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
    uint Version)
{
    public QuoteSurveyRef? Survey => SurveyId is { } id && SurveyNo is not null ? new QuoteSurveyRef(id, SurveyNo) : null;
}
