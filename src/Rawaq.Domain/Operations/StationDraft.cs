namespace Rawaq.Domain.Operations;

/// <summary>What a client sends for a station. <c>SortOrder</c> null keeps the position (an edit) or puts the station last (a create).</summary>
public sealed record StationDraft(string? Name, string? NameEn, StationKind? Kind, int? DoorsPerDay, bool Active, int? SortOrder);
