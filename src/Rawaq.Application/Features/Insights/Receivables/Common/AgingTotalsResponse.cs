namespace Rawaq.Application.Features.Insights.Receivables.Common;

public sealed record AgingTotalsResponse(decimal B30, decimal B60, decimal B90, decimal Total);
