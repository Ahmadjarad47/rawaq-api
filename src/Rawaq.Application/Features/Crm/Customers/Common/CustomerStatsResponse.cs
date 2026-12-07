namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>R5: <c>outstanding = total - paid</c>.</summary>
public sealed record CustomerStatsResponse(int Orders, decimal Total, decimal Paid, decimal Outstanding);
