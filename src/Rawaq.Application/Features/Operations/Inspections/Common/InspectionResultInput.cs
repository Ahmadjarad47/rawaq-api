namespace Rawaq.Application.Features.Operations.Inspections.Common;

/// <summary>One checked item as the client sends it: the check-item code, passed or not, and an optional note (200).</summary>
public sealed record InspectionResultInput(string? ItemCode, bool Pass, string? Note);
