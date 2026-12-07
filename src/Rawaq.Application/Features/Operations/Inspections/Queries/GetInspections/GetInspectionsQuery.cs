using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Operations.Inspections.Common;

namespace Rawaq.Application.Features.Operations.Inspections.Queries.GetInspections;

/// <summary>
/// A page of inspections, newest first (date, then id). <c>OrderId</c> the inspections of one order, <c>Outcome</c> is <c>pass</c>, <c>rework</c> or <c>reject</c>, <c>From</c> and <c>To</c> the inspection date
/// (inclusive). Cached 5 minutes under <c>inspections</c>, <c>orders</c> and <c>customers</c> (the order number and customer name are in the row).
/// </summary>
public sealed record GetInspectionsQuery(Guid? OrderId, string? Outcome, DateOnly? From, DateOnly? To, int Page, int PageSize) : IQuery<PagedList<InspectionListItem>>
{
    public static readonly IReadOnlyList<string> Outcomes = ["pass", "rework", "reject"];
}
