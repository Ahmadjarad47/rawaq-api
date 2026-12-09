using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Audit.Common;
using Rawaq.Application.Features.Identity.Audit.Queries.ExportAudit;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Audit.ExportAudit;

internal sealed class ExportAuditEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("audit/export", async (
                Guid? actorId, string? action, string? category, string? entity, Guid? entityId, DateOnly? from, DateOnly? to, string? q,
                string? format, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ExportAuditQuery(new AuditFilter(actorId, action, category, entity, entityId, from, to, q), format), ct)).ToExportResult())
            .RequireAuthorization(Permissions.UsersExport)
            .WithTags(IdentityTags.Audit)
            .WithSummary("تصدير سجل التدقيق CSV أو Excel (format=xlsx) (from و to إلزاميين، حد 10000 صف)");
}
