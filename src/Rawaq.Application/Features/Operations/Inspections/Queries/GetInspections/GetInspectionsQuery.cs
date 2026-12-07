using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Operations.Inspections.Common;

namespace Rawaq.Application.Features.Operations.Inspections.Queries.GetInspections;

/// <summary>
/// A page of inspections, newest first (date, then id). <c>OrderId</c> the inspections of one order, <c>Outcome</c> is <c>pass</c>, <c>rework</c> or <c>reject</c>, <c>From</c> and <c>To</c> the inspection date
/// (inclusive). <c>Include</c> is empty or <c>results</c>: every row then carries its results with their labels, from one extra query for the whole page (no read per row), so the screen does not fetch each
/// inspection. Cached 5 minutes under <c>inspections</c>, <c>orders</c> and <c>customers</c> (and <c>master-data</c> for the labels).
/// </summary>
public sealed record GetInspectionsQuery(Guid? OrderId, string? Outcome, DateOnly? From, DateOnly? To, int Page, int PageSize, string? Include = null) : IQuery<PagedList<InspectionListItem>>
{
    public const string ResultsInclude = "results";

    public static readonly IReadOnlyList<string> Outcomes = ["pass", "rework", "reject"];

    public bool IncludeResults => string.Equals(Include, ResultsInclude, StringComparison.Ordinal);
}
