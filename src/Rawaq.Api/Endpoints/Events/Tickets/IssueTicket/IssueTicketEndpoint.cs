using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Events.Tickets.Commands.IssueTicket;

namespace Rawaq.Api.Endpoints.Events.Tickets.IssueTicket;

internal sealed class IssueTicketEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("events/ticket", async (IssueTicketRequest? request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new IssueTicketCommand(request?.Scope), ct)).ToHttpResult())
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(EventsTags.Tickets)
            .WithSummary("تذكرة بث لمرة واحدة (60 ثانية) لفتح EventSource");
}
