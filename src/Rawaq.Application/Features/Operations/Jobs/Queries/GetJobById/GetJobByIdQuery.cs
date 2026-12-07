using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;

namespace Rawaq.Application.Features.Operations.Jobs.Queries.GetJobById;

/// <summary>One job with its order number and customer name, and its version (the ETag).</summary>
public sealed record GetJobByIdQuery(Guid Id) : IQuery<JobResponse>;
