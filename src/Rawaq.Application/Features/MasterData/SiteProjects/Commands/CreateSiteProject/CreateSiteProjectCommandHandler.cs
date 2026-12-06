using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.MasterData.SiteProjects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.MasterData.SiteProjects.Commands.CreateSiteProject;

internal sealed class CreateSiteProjectCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateSiteProjectCommand, SiteProjectResponse>
{
    public async ValueTask<Result<SiteProjectResponse>> Handle(CreateSiteProjectCommand command, CancellationToken cancellationToken)
    {
        var created = SiteProject.Create(command.Draft);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await db.EnsureReferencesAsync(command.Draft, null, cancellationToken) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        db.SiteProjects.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.ToResponse();
    }
}
