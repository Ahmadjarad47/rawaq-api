using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Calendar.Common;

/// <summary>R9: a lane of the calendar: a team with its kind, whether it takes jobs, the jobs a day it takes and its members (names in order).</summary>
public sealed record CalendarTeam(Guid Id, string Name, string? NameEn, TeamKind Kind, bool Active, int Capacity, IReadOnlyList<string> Members);
