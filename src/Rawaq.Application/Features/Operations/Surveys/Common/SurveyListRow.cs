using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Surveys.Common;

/// <summary>What the list query reads in one statement; the quotes of the page rows come from a second one.</summary>
internal sealed record SurveyListRow(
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
    uint Version);
