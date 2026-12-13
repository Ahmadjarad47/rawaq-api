using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Operations;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.UpdateJob;

internal sealed class UpdateJobCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IEnumerable<IJobScheduleObserver> observers) : ICommandHandler<UpdateJobCommand, JobResponse>
{
    public async ValueTask<Result<JobResponse>> Handle(UpdateJobCommand command, CancellationToken cancellationToken)
    {
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == command.Id, cancellationToken);
        if (job is null)
        {
            return JobErrors.NotFound;
        }

        if (!job.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var teamId = command.TeamId!.Value;
        var team = await db.Teams.AsNoTracking().Where(t => t.Id == teamId).Select(t => new { t.Kind, t.Active }).FirstOrDefaultAsync(cancellationToken);
        if (team is null)
        {
            return JobErrors.TeamNotFound;
        }

        if (team.Kind != job.Kind)
        {
            return JobErrors.KindMismatch;
        }

        if (teamId != job.TeamId && !team.Active)
        {
            return JobErrors.TeamInactive;
        }

        var draft = new JobDraft(job.OrderId, teamId, job.Kind, command.Date!.Value, command.Window!.Value, command.Address, command.Notes);
        if (job.Update(draft) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        // Part 27: a moved visit can mean a new customer message; the observers add their rows to this save.
        foreach (var observer in observers)
        {
            await observer.OnJobScheduledAsync(job, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await JobReader.LoadAsync(db, job.Id, cancellationToken) ?? throw new InvalidOperationException("The job that was just saved is missing.");
    }
}
