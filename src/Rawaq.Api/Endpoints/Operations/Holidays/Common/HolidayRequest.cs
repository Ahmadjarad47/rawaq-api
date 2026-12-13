namespace Rawaq.Api.Endpoints.Operations.Holidays.Common;

/// <summary>The body of a new public holiday: the day and its names.</summary>
public sealed record HolidayRequest(DateOnly? Date, string? Name, string? NameEn);
