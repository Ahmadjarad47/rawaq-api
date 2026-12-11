namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>The line with the lowest margin, for the dashboard card.</summary>
public sealed record MarginWorstResponse(decimal Margin, string DocNo);
