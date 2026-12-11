using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>
/// Everything the survey sheet PDF prints (spec 21 section 6); the renderer decides nothing, it only lays this out. There are no prices on it (the quote is the priced document).
/// <c>QuoteNos</c> are the quotes a converted survey became (the badge in the header).
/// </summary>
public sealed record SurveySheetDocument(
    DocumentLanguage Language,
    string No,
    DateOnly VisitDate,
    SurveyStatus Status,
    IReadOnlyList<string> QuoteNos,
    string ContactName,
    string Phone,
    string Address,
    string? City,
    string? TeamName,
    string? Surveyor,
    string? Notes,
    int DoorCount,
    IReadOnlyList<SurveySheetOpening> Openings,
    IReadOnlyList<SurveyProductTotal> Totals,
    CompanyInfo Company,
    ContactInfo Contact);
