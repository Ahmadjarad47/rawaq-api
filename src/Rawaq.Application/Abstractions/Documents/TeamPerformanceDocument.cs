namespace Rawaq.Application.Abstractions.Documents;

/// <summary>
/// The data of the team performance workbook (spec 24 section 5): the period, the working days it counted, the kind filter (null for all), whether the commission column is shown, the teams (delivery
/// first) and the jobs of the period.
/// </summary>
public sealed record TeamPerformanceDocument(
    DateOnly From,
    DateOnly To,
    int WorkDays,
    string? KindLabel,
    bool CommissionVisible,
    IReadOnlyList<TeamPerformanceSheetTeam> Teams,
    IReadOnlyList<TeamPerformanceSheetJob> Jobs);
