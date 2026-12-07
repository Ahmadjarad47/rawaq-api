namespace Rawaq.Domain.Operations;

/// <summary>What a client sends to record an inspection. <c>Outcome</c> null means "suggest it from the failed checks" (R10).</summary>
public sealed record InspectionDraft(
    Guid OrderId,
    DateOnly Date,
    string? Inspector,
    InspectionOutcome? Outcome,
    string? Notes,
    IReadOnlyList<InspectionResultDraft> Results);
