using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechJob;

/// <summary>Spec 17 R1, R4: a job of the technician's teams with everything the site needs; another team's job is <c>Job.NotFound</c> (404).</summary>
public sealed record GetTechJobQuery(Guid Id) : IQuery<TechJobResponse>;
