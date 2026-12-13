using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Operations;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.CreateJob;

internal sealed class CreateJobCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IEnumerable<IJobScheduleObserver> observers)
    : ICommandHandler<CreateJobCommand, JobResponse>
{
    public async ValueTask<Result<JobResponse>> Handle(CreateJobCommand command, CancellationToken cancellationToken)
    {
        var orderId = command.OrderId!.Value;
        var teamId = command.TeamId!.Value;

        var team = await db.Teams.AsNoTracking().Where(t => t.Id == teamId).Select(t => new { t.Kind, t.Active }).FirstOrDefaultAsync(cancellationToken);
        if (team is null)
        {
            return JobErrors.TeamNotFound;
        }

        if (!team.Active)
        {
            return JobErrors.TeamInactive;
        }

        // R14: the kind is the team kind; a client that names another one made a mistake.
        if (command.Kind is { } kind && kind != team.Kind)
        {
            return JobErrors.KindMismatch;
        }

        // The order lock (the one the stage service takes): two requests for one order, or a request and a stage change, run one after the other.
        await locks.AcquireAsync(OrderLocks.For(orderId), cancellationToken);
        var order = await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => new { o.Site, o.Status, o.Stage }).FirstOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return JobErrors.OrderNotFound;
        }

        var address = string.IsNullOrWhiteSpace(command.Address) ? order.Site : command.Address;
        var created = Job.Create(new JobDraft(orderId, teamId, team.Kind, command.Date!.Value, command.Window!.Value, address, command.Notes));
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (!OrderRules.IsActive(order.Status) || order.Stage != JobRules.ScheduleStage(team.Kind))
        {
            return JobErrors.OrderNotReady;
        }

        var kindOfJob = team.Kind;
        if (await db.Jobs.AnyAsync(j => j.OrderId == orderId && j.Kind == kindOfJob && j.Status != JobStatus.Failed, cancellationToken))
        {
            return JobErrors.AlreadyScheduled;
        }

        db.Jobs.Add(created.Value);

        // Part 27: the parts that react to a booked visit (the customer message of the tracking page) add their rows to this save.
        foreach (var observer in observers)
        {
            await observer.OnJobScheduledAsync(created.Value, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await JobReader.LoadAsync(db, created.Value.Id, cancellationToken) ?? throw new InvalidOperationException("The job that was just saved is missing.");
    }
}
