using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Operations;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Common;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.ChangeJobStatus;

internal sealed class ChangeJobStatusCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    IOrderStageService stages,
    IActivityLog activity,
    IClock clock,
    IEnumerable<IJobCompletionCheck> completionChecks) : ICommandHandler<ChangeJobStatusCommand, ChangeJobStatusResponse>
{
    public async ValueTask<Result<ChangeJobStatusResponse>> Handle(ChangeJobStatusCommand command, CancellationToken cancellationToken)
    {
        var status = command.Status!.Value;
        var orderId = await db.Jobs.AsNoTracking().Where(j => j.Id == command.Id).Select(j => (Guid?)j.OrderId).FirstOrDefaultAsync(cancellationToken);
        if (orderId is null)
        {
            return JobErrors.NotFound;
        }

        // The order lock first (the stage service takes the same one), then the job: a status change cannot run beside another job or stage change of the same order.
        await locks.AcquireAsync(OrderLocks.For(orderId.Value), cancellationToken);
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == command.Id, cancellationToken);
        if (job is null)
        {
            return JobErrors.NotFound;
        }

        if (!job.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var order = await db.Orders.AsNoTracking().Where(o => o.Id == job.OrderId).Select(o => new { o.No, o.Status, o.Stage }).FirstAsync(cancellationToken);

        // R19: a cancelled order's job can only be failed.
        if (order.Status == OrderStatus.Cancelled && status != JobStatus.Failed)
        {
            return JobErrors.OrderCancelled;
        }

        // R15: a failed job planned again takes the slot of its order and kind back, so no other live job may hold it.
        if (job.Status == JobStatus.Failed && status != JobStatus.Failed && JobRules.CanTransition(job.Status, status))
        {
            var (jobId, kind) = (job.Id, job.Kind);
            if (await db.Jobs.AnyAsync(j => j.OrderId == job.OrderId && j.Kind == kind && j.Status != JobStatus.Failed && j.Id != jobId, cancellationToken))
            {
                return JobErrors.AlreadyScheduled;
            }
        }

        // Part 15 R14: the checks a job must pass before it is done (the customer signature when the settings ask for it).
        if (status == JobStatus.Done && JobRules.CanTransition(job.Status, status))
        {
            foreach (var check in completionChecks)
            {
                if (await check.CheckAsync(job, cancellationToken) is { IsFailure: true } refused)
                {
                    return refused.Error;
                }
            }
        }

        if (job.ChangeStatus(status, clock.UtcNow) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        var installation = job.Kind == TeamKind.Installation;
        var subject = new ActivitySubject("jobs", job.Id, order.No);
        var moved = false;
        if (status == JobStatus.Done)
        {
            // R18: the stage the order reaches (null when it is already there or beyond).
            if (JobRules.StageForStatus(job.Kind, status, order.Stage) is { } target)
            {
                var result = await stages.MoveAsync(job.OrderId, target, cancellationToken);
                if (result.IsFailure)
                {
                    return result.Error;
                }

                moved = result.Value.FromStage != result.Value.ToStage;
            }

            activity.Write(ActivityKind.Delivery, ActivityTexts.JobCompleted(order.No, installation), subject);
        }
        else if (status == JobStatus.Failed)
        {
            activity.Write(ActivityKind.Delivery, ActivityTexts.JobFailed(order.No, installation), subject);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var response = await JobReader.LoadAsync(db, job.Id, cancellationToken) ?? throw new InvalidOperationException("The job that was just saved is missing.");
        var state = moved ? await OrderStates.LoadAsync(db, job.OrderId, cancellationToken) : null;
        return new ChangeJobStatusResponse(response, state);
    }
}
