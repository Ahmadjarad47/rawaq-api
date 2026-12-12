using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Queries.ExportTeamPerformance;

/// <summary>
/// The team performance of a period as a CSV or an Excel file (<c>Format</c> = csv | xlsx), same period and kind filter as the screen. The Excel has two sheets (the summary and the jobs, at most 10,000);
/// the commission column is in only when the caller may see it. Not cached.
/// </summary>
public sealed record ExportTeamPerformanceQuery(DateOnly From, DateOnly To, string? Kind, string? Format, bool CommissionVisible, DateOnly Today) : IQuery<ExportFile>;
