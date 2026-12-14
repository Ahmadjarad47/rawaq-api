namespace Rawaq.Application.Features.Operations.Calendar.Common;

/// <summary>
/// The delivery calendar of a period (spec 16 section 5): the days with the weekend and the public holidays, the team lanes, the jobs and (for <c>aftersales.view</c>) the service visits, and the load of
/// every team day against its capacity. <c>VisitsVisible</c> is false when the caller may not see the visits.
/// </summary>
public sealed record CalendarResponse(
    DateOnly From,
    DateOnly To,
    DateOnly Today,
    bool VisitsVisible,
    IReadOnlyList<CalendarDay> Days,
    IReadOnlyList<CalendarTeam> Teams,
    IReadOnlyList<CalendarEntry> Entries,
    IReadOnlyList<CalendarLoad> Load);
