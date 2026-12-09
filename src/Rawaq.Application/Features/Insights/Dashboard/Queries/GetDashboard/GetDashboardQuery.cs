using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Insights.Dashboard.Common;

namespace Rawaq.Application.Features.Insights.Dashboard.Queries.GetDashboard;

/// <summary>
/// The dashboard summary as of <c>Today</c> (Kuwait, from the clock). Cached 60 seconds in two parts (see the handler): the orders and
/// money part under <c>reports</c>, <c>orders</c> and <c>master-data</c>, the low-stock part under <c>stock</c> and <c>reports</c>. The
/// date is in the keys so "today" never goes stale after midnight.
/// </summary>
public sealed record GetDashboardQuery(DateOnly Today) : IQuery<DashboardResponse>;
