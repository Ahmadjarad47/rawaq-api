using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Roles.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Roles.Queries.GetRoleById;

internal sealed class GetRoleByIdQueryHandler(IApplicationDbContext db) : IQueryHandler<GetRoleByIdQuery, RoleResponse>
{
    public async ValueTask<Result<RoleResponse>> Handle(GetRoleByIdQuery query, CancellationToken cancellationToken)
    {
        var role = await db.Roles.AsNoTracking().Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == query.Id, cancellationToken);
        return role is null ? RoleErrors.NotFound : role.ToResponse(await db.CountMembersAsync(role.Id, cancellationToken));
    }
}
