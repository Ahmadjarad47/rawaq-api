using Rawaq.Domain.Operations;

namespace Rawaq.Api.Endpoints.Operations.Jobs.Common;

/// <summary>The body of a status change: <c>planned</c>, <c>on-the-way</c>, <c>done</c> or <c>failed</c> (kebab-case, not the front end <c>on_the_way</c>).</summary>
public sealed record JobStatusRequest(JobStatus? Status);
