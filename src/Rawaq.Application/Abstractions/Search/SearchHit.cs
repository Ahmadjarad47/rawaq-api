namespace Rawaq.Application.Abstractions.Search;

/// <summary>
/// One result (spec 14 section 4.1): the record type (singular), its id, what the palette shows (no amounts, R10), the status badge and the admin route
/// that opens it. <see cref="Match"/> is <c>exact</c>, <c>prefix</c> or <c>contains</c> (R7).
/// </summary>
public sealed record SearchHit(string Type, Guid Id, string Title, string? TitleEn, string? Subtitle, string? Status, string Route, string Match);
