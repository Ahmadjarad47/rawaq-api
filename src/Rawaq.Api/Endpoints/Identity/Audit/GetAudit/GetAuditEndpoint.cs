using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Audit.Common;
using Rawaq.Application.Features.Identity.Audit.Queries.GetAudit;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Audit.GetAudit;

internal sealed class GetAuditEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("audit", async (
                Guid? actorId, string? action, string? category, string? entity, Guid? entityId, DateOnly? from, DateOnly? to, string? q,
                string? after, int? limit, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetAuditQuery(new AuditFilter(actorId, action, category, entity, entityId, from, to, q), after, limit), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.UsersView)
            .WithTags(IdentityTags.Audit)
            .WithSummary("سجل التدقيق بالمؤشر (الأحدث أولاً): after و limit، وفلاتر actorId, action, category, entity, entityId, from, to, q")
            .WithDescription("from و to أيام بتوقيت الكويت (yyyy-MM-dd) وشاملة. category=security لتبويب الأمان.");
}
