using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.SiteProjects.Commands.DeleteSiteProject;

internal sealed class DeleteSiteProjectCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork) : ICommandHandler<DeleteSiteProjectCommand>
{
    public async ValueTask<Result> Handle(DeleteSiteProjectCommand command, CancellationToken cancellationToken)
    {
        var project = await db.SiteProjects.FirstOrDefaultAsync(p => p.Id == command.Id, cancellationToken);
        if (project is null)
        {
            return SiteProjectErrors.NotFound;
        }

        if (!project.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        db.SiteProjects.Remove(project);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
