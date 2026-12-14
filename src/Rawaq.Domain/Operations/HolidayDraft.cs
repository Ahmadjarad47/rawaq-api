namespace Rawaq.Domain.Operations;

/// <summary>What a client sends for a new public holiday: the day and its names.</summary>
public sealed record HolidayDraft(DateOnly? Day, string? Name, string? NameEn);
