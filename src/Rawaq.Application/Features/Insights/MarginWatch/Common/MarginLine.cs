namespace Rawaq.Application.Features.Insights.MarginWatch.Common;

/// <summary>A costed watched line: the row as the API shows it and whether it is under the limit (R6).</summary>
internal sealed record MarginLine(MarginWatchRow Row, bool Below);
