namespace Rawaq.Domain.Operations;

/// <summary>One checked item as the client sends it: the check-item code, passed or not, and an optional note.</summary>
public sealed record InspectionResultDraft(string? ItemCode, bool Pass, string? Note);
