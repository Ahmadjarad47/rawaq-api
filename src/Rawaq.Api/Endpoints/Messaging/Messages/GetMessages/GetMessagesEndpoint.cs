using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Messages.Queries.GetMessages;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Messaging.Messages.GetMessages;

internal sealed class GetMessagesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("messages", async (
                string? status, string? channel, string? templateCode, Guid? customerId, string? subjectType, Guid? subjectId, string? q, DateOnly? from, DateOnly? to, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetMessagesQuery(status, channel, templateCode, customerId, subjectType, subjectId, q, from, to, page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.CustomersView)
            .WithTags(MessagingTags.Messages)
            .WithSummary("سجل الرسائل الصادرة (customers.view): status، channel، templateCode، customerId، subjectType+subjectId، q (اسم/رقم)، from، to")
            .WithDescription("الأحدث أولاً. كل صف: id, templateCode, customerId, toName, toPhone, channel, status, lang, preview (80 حرف), subjectType, subjectId, queuedAt, queuedByName, sentAt, waLink, version.");
}
