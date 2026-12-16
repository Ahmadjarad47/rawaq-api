using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Events;
using Rawaq.Application.Features.Events.Tickets.Commands.RedeemTicket;
using Rawaq.Domain.Identity;
using Rawaq.Infrastructure.Analytics;

namespace Rawaq.Api.Endpoints.Analytics.Live.OpenStream;

internal sealed class OpenStreamEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("analytics/stream", async (
                string? ticket,
                ISender sender,
                IPermissionResolver permissions,
                AnalyticsBroker broker,
                AnalyticsSnapshotService snapshots,
                CancellationToken ct) =>
            {
                var redeemed = await sender.Send(new RedeemTicketCommand(ticket, TicketScopes.Analytics), ct);
                if (redeemed.IsFailure)
                {
                    return redeemed.Error.ToProblem();
                }

                if (!await permissions.HasPermissionAsync(redeemed.Value.UserId, Permissions.DashboardView, ct))
                {
                    return IdentityErrors.Forbidden.ToProblem();
                }

                var client = broker.Subscribe(redeemed.Value.UserId, redeemed.Value.SessionId);
                if (client is null)
                {
                    return Results.Problem(
                        detail: "الخادم وصل لحد اتصالات التحليلات. حاول لاحقاً.",
                        statusCode: StatusCodes.Status503ServiceUnavailable,
                        extensions: new Dictionary<string, object?> { ["code"] = "Sse.Capacity" });
                }

                return new AnalyticsStreamResult(client, snapshots);
            })
            .AllowAnonymous()
            .WithTags(AnalyticsTags.Live)
            .WithSummary("بث التحليلات الحيّ (SSE): يحتاج ticket بنطاق analytics من POST /events/ticket، ومستخدم بـ dashboard.view")
            .WithDescription("الإطارات: retry: 3000 أولاً، ثم event: snapshot (حالة اليوم كاملة)، ثم event: hit لكل زيارة وevent: pulse كل ~2 ث و: keep-alive كل 15 ث. بلا أسطر id (كل اتصال يبدأ بلقطة). التذكرة لمرة واحدة. 401 Sse.TicketInvalid، 403 بلا dashboard.view.");
}
