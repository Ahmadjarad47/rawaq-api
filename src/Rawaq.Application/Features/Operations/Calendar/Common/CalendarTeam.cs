using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Calendar.Common;

/// <summary>
/// R9: a lane of the calendar: a team with its kind, whether it takes jobs, the jobs a day it takes and its members (names in order). R18: the jobs it finished in the shown period, how many of them on time and
/// the on-time share (part 24 R3 and R4, the same numbers as the team performance report for that period; null when it finished none).
/// </summary>
public sealed record CalendarTeam(Guid Id, string Name, string? NameEn, TeamKind Kind, bool Active, int Capacity, IReadOnlyList<string> Members, int JobsDone = 0, int OnTime = 0, decimal? OnTimePct = null);
