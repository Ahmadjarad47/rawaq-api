namespace Rawaq.Application.Features.Operations.Calendar.Common;

/// <summary>The public holiday on a calendar day.</summary>
public sealed record CalendarHoliday(Guid Id, string Name, string? NameEn);
