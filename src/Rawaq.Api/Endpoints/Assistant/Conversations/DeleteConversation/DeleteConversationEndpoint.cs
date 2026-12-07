using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Assistant.Conversations.Commands.DeleteConversation;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Assistant.Conversations.DeleteConversation;

internal sealed class DeleteConversationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("assistant/conversations/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteConversationCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AssistantView)
            .WithTags(AssistantTags.Chat)
            .WithSummary("حذف محادثة مع رسائلها (assistant.view، If-Match)")
            .WithDescription("204. حذف فعلي. 409 Assistant.Busy أثناء الجواب، 412/428 للنسخة، 404 محادثة غيرك.");
}
