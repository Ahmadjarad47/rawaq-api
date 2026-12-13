using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Abstractions.Documents;

/// <summary>
/// The day sheet of a team (spec 16 R15, section 6.2): the summary page (the team, the day, the members, the load against the capacity and the route) and then a job card for every job of the day.
/// </summary>
public sealed record DaySheetDocument(
    DocumentLanguage Language,
    DateOnly Date,
    string TeamName,
    TeamKind TeamKind,
    IReadOnlyList<string> Members,
    int Capacity,
    IReadOnlyList<DaySheetRow> Rows,
    IReadOnlyList<JobCardDocument> Cards,
    CompanyInfo Company,
    ContactInfo Contact);
