using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Assistant.Status.Queries.GetAssistantStatus;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Assistant.Status.GetAssistantStatus;

internal sealed class GetAssistantStatusEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("assistant/status", async (ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetAssistantStatusQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AssistantView)
            .WithTags(AssistantTags.Admin)
            .WithSummary("حالة المساعد (assistant.view): مفعّل؟ وحدود المستخدم اليوم")
            .WithDescription("{ enabled, model, limits:{dailyQuestions, usedToday, maxQuestionsPerConversation} }. enabled=false يعني ما في مفتاح Anthropic على الخادم.");
}
