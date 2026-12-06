using Mediator;
using Microsoft.Extensions.Options;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Features.Events.Tickets.Commands.RedeemTicket;
using Rawaq.Infrastructure.Events;
using Rawaq.Infrastructure.Outbox;

namespace Rawaq.Api.Endpoints.Events.Live.OpenStream;

internal sealed class OpenStreamEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("events/stream", async (
                HttpContext http,
                string? ticket,
                string? lastEventId,
                ISender sender,
                EventStreamBroker broker,
                IOptions<EventsOptions> options,
                CancellationToken ct) =>
            {
                var redeemed = await sender.Send(new RedeemTicketCommand(ticket, TicketScopes.Events), ct);
                if (redeemed.IsFailure)
                {
                    return redeemed.Error.ToProblem();
                }

                var client = broker.Subscribe(redeemed.Value.UserId, redeemed.Value.SessionId);
                if (client is null)
                {
                    return Results.Problem(
                        detail: "الخادم وصل لحد اتصالات البث. حاول لاحقاً.",
                        statusCode: StatusCodes.Status503ServiceUnavailable,
                        extensions: new Dictionary<string, object?> { ["code"] = "Sse.Capacity" });
                }

                http.Response.Headers.CacheControl = "no-cache";
                http.Response.Headers["X-Accel-Buffering"] = "no";
                var resume = http.Request.Headers["Last-Event-ID"].ToString();
                return TypedResults.ServerSentEvents(
                    EventStreamWriter.WriteAsync(broker, client, string.IsNullOrEmpty(resume) ? lastEventId : resume,
                        TimeSpan.FromSeconds(options.Value.PingSeconds), ct));
            })
            .AllowAnonymous()
            .WithTags(EventsTags.Live)
            .WithSummary("بث الأحداث الحية (SSE): يحتاج ticket من POST /events/ticket، ويدعم Last-Event-ID");
}
