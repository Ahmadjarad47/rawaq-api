using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Usage;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Commands.DeleteProject;

internal sealed class DeleteProjectCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    IEnumerable<IUsageCounter<ContractProject>> counters) : ICommandHandler<DeleteProjectCommand>
{
    public async ValueTask<Result> Handle(DeleteProjectCommand command, CancellationToken cancellationToken)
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

        var usage = await UsageCollector.CollectAsync(counters, project, cancellationToken);
        if (usage.Count > 0)
        {
            return ProjectErrors.InUse(usage);
        }

        db.ContractProjects.Remove(project);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
