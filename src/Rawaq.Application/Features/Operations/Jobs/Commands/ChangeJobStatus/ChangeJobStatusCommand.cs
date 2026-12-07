using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.ChangeJobStatus;

/// <summary>
/// R17 to R19: moves a job to a new status (If-Match). <c>planned</c> and <c>on-the-way</c> swap, either ends as <c>done</c> or <c>failed</c>, a failed job is planned again (when no other live job of its kind exists:
/// <c>Job.AlreadyScheduled</c>), done is final (<c>Job.InvalidTransition</c>). A cancelled order accepts only <c>failed</c> (<c>Job.OrderCancelled</c>). <c>done</c> stamps the completion time and, in the same transaction,
/// moves the order to the completion stage of the kind (4 for a delivery, 5 for an installation) through the order stage service when it is behind it; <c>done</c> and <c>failed</c> write a <c>delivery</c> activity line.
/// </summary>
public sealed record ChangeJobStatusCommand(Guid Id, JobStatus? Status, uint ExpectedVersion) : ICommand<ChangeJobStatusResponse>, ITransactionalCommand;
