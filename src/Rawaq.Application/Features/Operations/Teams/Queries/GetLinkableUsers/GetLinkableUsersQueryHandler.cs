// ToLower() is translated to SQL lower(); the culture overloads are not translatable.
#pragma warning disable CA1304, CA1311, CA1862
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Teams.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Operations.Teams.Queries.GetLinkableUsers;

internal sealed class GetLinkableUsersQueryHandler(IApplicationDbContext db) : IQueryHandler<GetLinkableUsersQuery, IReadOnlyList<LinkableUserResponse>>
{
    public async ValueTask<Result<IReadOnlyList<LinkableUserResponse>>> Handle(GetLinkableUsersQuery query, CancellationToken cancellationToken)
    {
        var users = db.Users.AsNoTracking().Where(u => u.DeletedAt == null && u.Status != UserStatus.Suspended);
        if (query.Q?.Trim().ToLowerInvariant() is { Length: > 0 } q)
        {
            users = users.Where(u => u.Name.ToLower().Contains(q) || u.NameEn.ToLower().Contains(q) || u.Email.Contains(q));
        }

        var rows = await users.OrderBy(u => u.Name).ThenBy(u => u.Id).Take(GetLinkableUsersQuery.Limit)
            .Select(u => new { u.Id, u.Name, u.NameEn, u.Email, RoleName = u.Role.Name, RoleNameEn = u.Role.NameEn })
            .ToListAsync(cancellationToken);
        var ids = rows.Select(r => r.Id).ToList();
        var teams = (await (from m in db.Teams.AsNoTracking().SelectMany(t => t.Members, (t, m) => new { t.Id, t.Name, t.NameEn, m.UserId })
                            where m.UserId != null && ids.Contains(m.UserId.Value)
                            select m).ToListAsync(cancellationToken))
            .ToLookup(m => m.UserId!.Value, m => new LinkedTeamResponse(m.Id, m.Name, m.NameEn));

        return Result.Success<IReadOnlyList<LinkableUserResponse>>([.. rows.Select(r => new LinkableUserResponse(r.Id, r.Name, r.NameEn, r.Email, r.RoleName, r.RoleNameEn, [.. teams[r.Id].DistinctBy(t => t.Id)]))]);
    }
}
