using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.SiteProjects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.SiteProjects.Commands.UpdateSiteProject;

internal sealed class UpdateSiteProjectCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateSiteProjectCommand, SiteProjectResponse>
{
    public async ValueTask<Result<SiteProjectResponse>> Handle(UpdateSiteProjectCommand command, CancellationToken cancellationToken)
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

        if (SiteProject.Validate(command.Draft) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (await db.EnsureReferencesAsync(command.Draft, project, cancellationToken) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        if (project.Update(command.Draft) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return project.ToResponse();
    }
}
