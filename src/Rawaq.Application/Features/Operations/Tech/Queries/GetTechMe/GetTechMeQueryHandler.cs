using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Tech.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Operations.Tech.Queries.GetTechMe;

internal sealed class GetTechMeQueryHandler(IApplicationDbContext db, TechScope scope, IPermissionResolver permissions, IClock clock) : IQueryHandler<GetTechMeQuery, TechMeResponse>
{
    public async ValueTask<Result<TechMeResponse>> Handle(GetTechMeQuery query, CancellationToken cancellationToken)
    {
        var me = scope.UserId;
        var user = await db.Users.AsNoTracking().Where(u => u.Id == me).Select(u => new { u.Name, u.NameEn, u.Email }).FirstOrDefaultAsync(cancellationToken);
        var teamIds = await scope.TeamsAsync(cancellationToken);
        var teams = await db.Teams.AsNoTracking().Include(t => t.Members).Where(t => teamIds.Contains(t.Id)).OrderBy(t => t.Kind).ThenBy(t => t.Name).ToListAsync(cancellationToken);
        var settings = await db.AppSettings.AsNoTracking().Select(s => new { s.RequireDeliverySignature, s.RequireInstallationSignature }).FirstAsync(cancellationToken);

        return new TechMeResponse(
            me,
            user?.Name ?? string.Empty,
            string.IsNullOrWhiteSpace(user?.NameEn) ? null : user.NameEn,
            user?.Email ?? string.Empty,
            clock.Today,
            [.. teams.Select(t => new TechTeamResponse(t.Id, t.Name, t.NameEn, t.Kind, [.. t.Members.OrderBy(m => m.Position).Select(m => m.Name)]))],
            new TechCan(
                await permissions.HasPermissionAsync(me, Permissions.DeliveryEdit, cancellationToken),
                await permissions.HasPermissionAsync(me, Permissions.AftersalesView, cancellationToken),
                await permissions.HasPermissionAsync(me, Permissions.AftersalesEdit, cancellationToken)),
            new TechSignatureRules(settings.RequireDeliverySignature, settings.RequireInstallationSignature));
    }
}
