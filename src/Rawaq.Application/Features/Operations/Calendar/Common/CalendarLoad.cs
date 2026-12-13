namespace Rawaq.Application.Features.Operations.Calendar.Common;

/// <summary>R10: the jobs (not failed) and visits of a team on a day against the jobs a day it takes; <c>Over</c> is a warning, never a block.</summary>
public sealed record CalendarLoad(Guid TeamId, DateOnly Date, int Count, int Capacity, bool Over);
