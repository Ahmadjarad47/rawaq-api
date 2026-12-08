using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Assistant.Conversations.Queries.GetConversationById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Assistant.Conversations.GetConversationById;

internal sealed class GetConversationByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("assistant/conversations/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetConversationByIdQuery(id), ct)).ToETagResult(response, c => c.Version))
            .RequireAuthorization(Permissions.AssistantView)
            .WithTags(AssistantTags.Chat)
            .WithSummary("محادثة مع رسائلها (assistant.view، ETag)")
            .WithDescription("{ id, title, questionCount, createdAt, version, messages:[{id, seq, role: user|assistant, text, tools:[{name, label, ok, denied, ms}], status: complete|interrupted|failed, createdAt}] }. محادثة غيرك 404.");
}
