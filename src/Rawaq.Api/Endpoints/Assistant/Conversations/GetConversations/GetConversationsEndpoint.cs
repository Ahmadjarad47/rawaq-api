using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Assistant.Conversations.Queries.GetConversations;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Assistant.Conversations.GetConversations;

internal sealed class GetConversationsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("assistant/conversations", async (string? after, int? limit, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetConversationsQuery(after, limit), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AssistantView)
            .WithTags(AssistantTags.Chat)
            .WithSummary("محادثاتي مع المساعد (assistant.view): الأحدث أولاً، ?after=&limit= (20 افتراضياً، حتى 50)")
            .WithDescription("{ items:[{id, title, questionCount, lastMessageAt, version}], nextCursor, hasMore }. محادثات المستخدم الحالي فقط.");
}
