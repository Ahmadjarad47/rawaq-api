namespace Rawaq.Application.Features.Insights.Receivables.Common;

/// <summary>What one customer still owes, by the age of the order since its order date (R10): up to 30 days, 31 to 60, over 60.</summary>
public sealed record AgingRowResponse(Guid CustomerId, string CustomerName, decimal B30, decimal B60, decimal B90, decimal Total);
