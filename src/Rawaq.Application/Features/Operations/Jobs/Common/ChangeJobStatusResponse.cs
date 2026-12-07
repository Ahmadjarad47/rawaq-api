using Rawaq.Application.Features.Operations.Common;

namespace Rawaq.Application.Features.Operations.Jobs.Common;

/// <summary>What a status change answers: the job and, when the status moved the order to another stage, the order as it stands after it (null when the order did not move).</summary>
public sealed record ChangeJobStatusResponse(JobResponse Job, OrderStateResponse? Order);
