using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Tech.Commands.ChangeTechJobStatus;

/// <summary>
/// Spec 17 R5, R6: moves a job of the technician's teams through the status change of part 08 (its rules, the order stage, the completion checks of part 15) with If-Match. With a <c>Key</c> already used
/// for the same job by the same user it changes nothing and answers the job as it is (a replay); another team's job is <c>Job.NotFound</c>.
/// </summary>
public sealed record ChangeTechJobStatusCommand(Guid Id, JobStatus? Status, uint ExpectedVersion, Guid? Key) : ICommand<TechWrite<TechJobResponse>>, ITransactionalCommand;
