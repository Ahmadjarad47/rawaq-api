using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Assistant.Conversations.Commands.CreateConversation;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Assistant.Conversations.CreateConversation;

internal sealed class CreateConversationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("assistant/conversations", async (CreateConversationRequest? r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateConversationCommand(r?.Title), ct))
                    .ToCreatedETagResult(response, c => c.Version, c => "/api/v1/assistant/conversations/" + c.Id))
            .RequireAuthorization(Permissions.AssistantView)
            .WithTags(AssistantTags.Chat)
            .WithSummary("محادثة جديدة (assistant.view): { title? }؛ بدون عنوان تاخد بداية أول سؤال")
            .WithDescription("201 مع ETag. 400 Assistant.TitleInvalid (أكتر من 120 حرف).");
}
