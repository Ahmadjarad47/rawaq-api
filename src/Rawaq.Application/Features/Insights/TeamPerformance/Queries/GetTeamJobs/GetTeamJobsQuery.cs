using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Insights.TeamPerformance.Common;

namespace Rawaq.Application.Features.Insights.TeamPerformance.Queries.GetTeamJobs;

/// <summary>R12: the jobs of one team in the period (done in it or first put on in it), newest day first, a page at a time. Not cached.</summary>
public sealed record GetTeamJobsQuery(Guid TeamId, DateOnly From, DateOnly To, int Page, int PageSize) : IQuery<PagedList<TeamJobItem>>;
