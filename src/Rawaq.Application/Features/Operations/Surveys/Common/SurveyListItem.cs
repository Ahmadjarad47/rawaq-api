using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>A survey row of the list: the openings count and the door count (the sum of the quantities) and the quotes it became.</summary>
public sealed record SurveyListItem(
    Guid Id,
    string No,
    string ContactName,
    string Phone,
    string Address,
    DateOnly VisitDate,
    string? TeamName,
    string? Surveyor,
    SurveyStatus Status,
    int OpeningsCount,
    int DoorCount,
    IReadOnlyList<SurveyQuoteRef> Quotes,
    uint Version);
