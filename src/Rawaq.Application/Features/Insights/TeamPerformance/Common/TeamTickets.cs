namespace Rawaq.Application.Features.Insights.TeamPerformance.Common;

/// <summary>R7: the service tickets opened in the period on doors a team installed, and how many of them were in warranty.</summary>
public sealed record TeamTickets(int Total, int InWarranty);
