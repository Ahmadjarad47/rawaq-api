using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Insights.CostChanges.Common;

namespace Rawaq.Application.Features.Insights.CostChanges.Queries.GetCostChanges;

/// <summary>The latest price changes of all materials, newest first, between <c>From</c> and <c>To</c> (Kuwait business days, both inclusive, either may be empty).</summary>
public sealed record GetCostChangesQuery(DateOnly? From, DateOnly? To, int Page, int PageSize) : IQuery<PagedList<CostChangeRow>>;
