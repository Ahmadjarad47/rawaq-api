using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Digest.Queries.GetDigest;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Messaging.Digest.GetDigest;

internal sealed class GetDigestEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/digest", async (DateOnly? day, ISender sender, CancellationToken ct) => (await sender.Send(new GetDigestQuery(day), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DashboardView)
            .WithTags(MessagingTags.Digest)
            .WithSummary("ملخص الصبح (dashboard.view): day (افتراضي اليوم)")
            .WithDescription("{ day, severity, blocks: [{ code, order, title{ar,en}, lines[{ar,en}], link, severity }] } بقواعد ثابتة بدون ذكاء اصطناعي. نفس محتوى التنبيه.");
}
