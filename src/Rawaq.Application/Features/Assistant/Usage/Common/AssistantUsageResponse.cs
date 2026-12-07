namespace Rawaq.Application.Features.Assistant.Usage.Common;

/// <summary>The assistant usage of a period, one row per user (most questions first), and the totals.</summary>
public sealed record AssistantUsageResponse(DateOnly From, DateOnly To, IReadOnlyList<AssistantUsageRow> Rows, AssistantUsageRow Totals);
