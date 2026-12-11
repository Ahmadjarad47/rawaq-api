using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;

namespace Rawaq.Application.Features.Sales.Projects.Common;

/// <summary>
/// A project's money is added up from its orders, so every change to an order of a project is a change to the project too (spec 20 section 2): its version moves
/// (the ETag), and the audit, the <c>projects</c> event and the cache tags follow. Does nothing for an order that has no project.
/// </summary>
internal static class ProjectTouch
{
    public static async Task TouchProjectAsync(this IApplicationDbContext db, Guid? projectId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (projectId is not { } id)
        {
            return;
        }

        var project = await db.ContractProjects.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        project?.Touch(at, null);
    }
}
