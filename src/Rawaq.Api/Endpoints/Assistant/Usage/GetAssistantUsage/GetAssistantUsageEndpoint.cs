using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Assistant.Usage.Queries.GetAssistantUsage;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Assistant.Usage.GetAssistantUsage;

internal sealed class GetAssistantUsageEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("assistant/usage", async (DateOnly? from, DateOnly? to, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetAssistantUsageQuery(from, to), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AssistantApprove)
            .WithTags(AssistantTags.Admin)
            .WithSummary("استهلاك المساعد لكل مستخدم (assistant.approve): ?from&to (الشهر الحالي افتراضياً، حتى 366 يوماً)")
            .WithDescription("{ from, to, rows:[{userId, userName, questions, inputTokens, outputTokens, cacheReadTokens, failed}], totals }.");
}
