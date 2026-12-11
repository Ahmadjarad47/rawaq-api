using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Sales.Projects.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Projects.Commands.CreateProject;

internal sealed class CreateProjectCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, INumberAllocator numbers, IActivityLog activity, IClock clock)
    : ICommandHandler<CreateProjectCommand, ProjectResponse>
{
    public async ValueTask<Result<ProjectResponse>> Handle(CreateProjectCommand command, CancellationToken cancellationToken)
    {
        // R3: the retention a project starts with is the customer's default unless the request says otherwise.
        var defaultPercent = command.RetentionPercent is null && command.CustomerId != Guid.Empty
            ? await db.ContractorTerms.AsNoTracking().Where(t => t.Id == command.CustomerId).Select(t => (decimal?)t.DefaultRetentionPercent).FirstOrDefaultAsync(cancellationToken)
            : null;
        var draft = new ProjectDraft(
            command.CustomerId,
            command.Name ?? string.Empty,
            command.Site ?? string.Empty,
            command.RetentionPercent ?? defaultPercent ?? 0m,
            command.RetentionMonths ?? ContractProject.DefaultRetentionMonths,
            command.ExpectedHandover,
            command.Notes);
        if (ContractProject.FailedRules(draft) is { Count: > 0 } failed)
        {
            return ProjectErrors.Invalid(failed);
        }

        if (await db.EnsureCustomerAsync(draft.CustomerId, null, cancellationToken) is { IsFailure: true } customer)
        {
            return customer.Error;
        }

        var year = clock.Today.Year;
        var no = ContractProject.FormatNo(year, await numbers.NextAsync(ProjectNumbers.Scope, (short)year, cancellationToken));
        var created = ContractProject.Create(no, draft);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var project = created.Value;
        db.ContractProjects.Add(project);
        activity.Write(ActivityKind.Project, ActivityTexts.ProjectCreated(project.No, project.Name), new ActivitySubject("projects", project.Id, project.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ProjectReader.LoadAsync(db, project.Id, cancellationToken) ?? throw new InvalidOperationException("The project that was just saved is missing.");
    }
}
