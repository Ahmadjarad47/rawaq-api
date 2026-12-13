namespace Rawaq.Application.Features.Operations.Calendar.Common;

/// <summary>R6: a day of the calendar: Friday or Saturday (<c>Weekend</c>, no job), a working day of the factory calendar, and the public holiday on it if any.</summary>
public sealed record CalendarDay(DateOnly Date, bool Weekend, bool WorkDay, CalendarHoliday? Holiday);
