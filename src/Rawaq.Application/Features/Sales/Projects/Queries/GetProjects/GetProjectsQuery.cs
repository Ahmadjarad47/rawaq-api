using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Sales.Projects.Common;

namespace Rawaq.Application.Features.Sales.Projects.Queries.GetProjects;

/// <summary>A page of contract projects (spec 20 section 5) with their money figures. Cached 5 minutes (tags <c>projects</c>, <c>orders</c>, <c>customers</c>); the free-text filter <c>Q</c> is not cached.</summary>
public sealed record GetProjectsQuery(ProjectFilter Filter, int Page, int PageSize) : IQuery<PagedList<ProjectListItem>>;
