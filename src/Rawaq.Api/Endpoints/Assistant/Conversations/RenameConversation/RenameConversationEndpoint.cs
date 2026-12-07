using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Assistant.Conversations.Commands.RenameConversation;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Assistant.Conversations.RenameConversation;

internal sealed class RenameConversationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch("assistant/conversations/{id:guid}", async (Guid id, RenameConversationRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new RenameConversationCommand(id, r.Title, version), ct)).ToETagResult(http.Response, c => c.Version))
            .RequireAuthorization(Permissions.AssistantView)
            .WithTags(AssistantTags.Chat)
            .WithSummary("إعادة تسمية محادثة (assistant.view، If-Match): { title }")
            .WithDescription("400 Assistant.TitleInvalid (1..120 حرف)، 412 نسخة قديمة، 428 بدون If-Match، 404 محادثة غيرك.");
}
