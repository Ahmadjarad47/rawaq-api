using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Commands.ReleaseRetention;

internal sealed class ReleaseRetentionCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IActivityLog activity, IClock clock)
    : ICommandHandler<ReleaseRetentionCommand, ProjectResponse>
{
    public async ValueTask<Result<ProjectResponse>> Handle(ReleaseRetentionCommand command, CancellationToken cancellationToken)
    {
        await locks.AcquireAsync(ProjectLocks.For(command.Id), cancellationToken);
        var project = await db.ContractProjects.FirstOrDefaultAsync(p => p.Id == command.Id, cancellationToken);
        if (project is null)
        {
            return ProjectErrors.NotFound;
        }

        if (!project.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        var totals = await ProjectReader.TotalsOfAsync(db, project.Id, cancellationToken);
        var held = ContractProject.RetentionOf(project.RetentionPercent, totals.Invoiced);
        if (project.ReleaseRetention(command.On!.Value, command.Early == true, held, clock.Today, clock.UtcNow, null) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        activity.Write(ActivityKind.Project, ActivityTexts.RetentionReleased(project.No, held), new ActivitySubject("projects", project.Id, project.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ProjectReader.LoadAsync(db, project.Id, cancellationToken) ?? throw new InvalidOperationException("The project that was just saved is missing.");
    }
}
