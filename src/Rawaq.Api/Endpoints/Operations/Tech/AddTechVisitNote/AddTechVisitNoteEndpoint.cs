using Mediator;
using Rawaq.Api.Endpoints.Operations.Tech.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Commands.AddTechVisitNote;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.AddTechVisitNote;

internal sealed class AddTechVisitNoteEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("tech/visits/{id:guid}/notes", async (Guid id, FieldNoteRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.TryReadIdempotencyKey(out var key, out var problem)
                    ? (await sender.Send(new AddTechVisitNoteCommand(id, r.Text, key), ct)).ToTechCreatedResult(http.Response, _ => $"/api/v1/tech/visits/{id}")
                    : problem!)
            .RequireAuthorization(Permissions.DeliveryView, Permissions.AftersalesEdit)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: ملاحظة ميدانية على زيارة (delivery.view + aftersales.edit، Idempotency-Key اختياري)")
            .WithDescription("201 { id, text, authorName, createdAt, mine } وسطر نشاط service؛ نفس المفتاح ← 200 نفس الملاحظة. النص 1..500 وإلا 400 FieldNote.Invalid.");
}
