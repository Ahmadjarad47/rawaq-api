namespace Rawaq.Application.Features.Insights.Receivables.Common;

public sealed record ReceivablesAgingResponse(IReadOnlyList<AgingRowResponse> Rows, AgingTotalsResponse Totals);
