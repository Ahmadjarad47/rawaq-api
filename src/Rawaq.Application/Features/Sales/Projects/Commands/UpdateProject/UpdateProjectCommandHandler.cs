using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Commands.UpdateProject;

internal sealed class UpdateProjectCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IDbLocks locks, IClock clock)
    : ICommandHandler<UpdateProjectCommand, ProjectResponse>
{
    public async ValueTask<Result<ProjectResponse>> Handle(UpdateProjectCommand command, CancellationToken cancellationToken)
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

        var draft = new ProjectDraft(
            command.CustomerId,
            command.Name ?? string.Empty,
            command.Site ?? string.Empty,
            command.RetentionPercent ?? project.RetentionPercent,
            command.RetentionMonths ?? project.RetentionMonths,
            command.ExpectedHandover,
            command.Notes);
        if (ContractProject.FailedRules(draft) is { Count: > 0 } failed)
        {
            return ProjectErrors.Invalid(failed);
        }

        if (await db.EnsureCustomerAsync(draft.CustomerId, project.CustomerId, cancellationToken) is { IsFailure: true } customer)
        {
            return customer.Error;
        }

        var hasOrders = draft.CustomerId != project.CustomerId && await db.Orders.AnyAsync(o => o.ProjectId == project.Id, cancellationToken);
        if (project.Update(draft, hasOrders, clock.UtcNow, null) is { IsFailure: true } refused)
        {
            return refused.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ProjectReader.LoadAsync(db, project.Id, cancellationToken) ?? throw new InvalidOperationException("The project that was just saved is missing.");
    }
}
