using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Users.Queries.GetDepartments;

internal sealed class GetDepartmentsQueryHandler(IApplicationDbContext db) : IQueryHandler<GetDepartmentsQuery, IReadOnlyList<string>>
{
    public async ValueTask<Result<IReadOnlyList<string>>> Handle(GetDepartmentsQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> departments = await db.Users.AsNoTracking()
            .Where(u => u.DeletedAt == null && u.Department != string.Empty)
            .Select(u => u.Department)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync(cancellationToken);
        return Result.Success(departments);
    }
}
