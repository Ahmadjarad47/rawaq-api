using Rawaq.Domain.Operations;

namespace Rawaq.Api.Endpoints.Operations.Tech.Common;

/// <summary>The body of a job status change in the technician app: <c>planned</c>, <c>on-the-way</c>, <c>done</c> or <c>failed</c>.</summary>
public sealed record TechJobStatusRequest(JobStatus? Status);
