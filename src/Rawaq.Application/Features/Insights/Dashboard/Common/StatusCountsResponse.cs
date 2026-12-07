namespace Rawaq.Application.Features.Insights.Dashboard.Common;

/// <summary>R1: the orders by mutually exclusive status key; a late active order counts as <c>Overdue</c> instead of its own status, and <c>All</c> is every order.</summary>
public sealed record StatusCountsResponse(int All, int Pending, int InProgress, int Completed, int Cancelled, int Overdue);
