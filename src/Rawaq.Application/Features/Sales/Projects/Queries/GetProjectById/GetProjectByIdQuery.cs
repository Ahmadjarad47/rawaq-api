using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Projects.Common;

namespace Rawaq.Application.Features.Sales.Projects.Queries.GetProjectById;

/// <summary>One project with its totals, retention and orders (spec 20 section 5). Cached 5 minutes under the tags <c>projects:{id}</c>, <c>orders</c> and <c>customers</c>.</summary>
public sealed record GetProjectByIdQuery(Guid Id) : IQuery<ProjectResponse>;
