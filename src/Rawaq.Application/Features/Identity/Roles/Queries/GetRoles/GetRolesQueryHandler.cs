using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Roles.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Identity.Roles.Queries.GetRoles;

internal sealed class GetRolesQueryHandler(IApplicationDbContext db) : IQueryHandler<GetRolesQuery, IReadOnlyList<RoleResponse>>
{
    public async ValueTask<Result<IReadOnlyList<RoleResponse>>> Handle(GetRolesQuery query, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.AsNoTracking().Include(r => r.Permissions).OrderByDescending(r => r.IsSystem).ThenBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
        var counts = await db.Users.AsNoTracking().Where(u => u.DeletedAt == null)
            .GroupBy(u => u.RoleId)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.RoleId, g => g.Count, cancellationToken);

        IReadOnlyList<RoleResponse> result = [.. roles.Select(r => r.ToResponse(counts.GetValueOrDefault(r.Id)))];
        return Result.Success(result);
    }
}
