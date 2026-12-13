using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Insights.MarginWatch.Common;

namespace Rawaq.Application.Features.Insights.MarginWatch.Queries.ExportMarginWatch;

/// <summary>The margin watch list as a CSV or an Excel file (<c>Format</c> = csv | xlsx), with the filters and sorting of the list, at most 10,000 rows. Not cached.</summary>
public sealed record ExportMarginWatchQuery(MarginWatchFilter Filter, string? Format = null) : IQuery<ExportFile>, IMarginWatchFilterQuery;
