using Mediator;
using Rawaq.Api.Endpoints.Operations.Tech.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Commands.CompleteTechVisit;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.CompleteTechVisit;

internal sealed class CompleteTechVisitEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("tech/visits/{id:guid}/done", async (Guid id, CompleteVisitRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                if (!http.Request.TryReadIdempotencyKey(out var key, out var keyProblem))
                {
                    return keyProblem!;
                }

                return (await sender.Send(new CompleteTechVisitCommand(id, r.ResolutionNote, r.ChargeAmount, version, key), ct)).ToTechResult(http.Response, v => v.Version);
            })
            .RequireAuthorization(Permissions.DeliveryView, Permissions.AftersalesEdit)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: إنجاز زيارة صيانة (delivery.view + aftersales.edit، If-Match، Idempotency-Key اختياري) بقواعد 19")
            .WithDescription("200 الزيارة + ETag. resolutionNote 3..500 مطلوبة (400 ServiceTicket.ResolutionRequired)، chargeAmount اختياري (409 ServiceTicket.ChargeInWarranty)، المنجزة ← 409 ServiceTicket.InvalidTransition. الإعادة بنفس المفتاح ← 200 مع Idempotent-Replay: true.");
}
