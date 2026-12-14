using Mediator;
using Rawaq.Api.Endpoints.Operations.Tech.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Commands.AddTechJobNote;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.AddTechJobNote;

internal sealed class AddTechJobNoteEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("tech/jobs/{id:guid}/notes", async (Guid id, FieldNoteRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.TryReadIdempotencyKey(out var key, out var problem)
                    ? (await sender.Send(new AddTechJobNoteCommand(id, r.Text, key), ct)).ToTechCreatedResult(http.Response, _ => $"/api/v1/tech/jobs/{id}")
                    : problem!)
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: ملاحظة ميدانية على مهمة (delivery.edit، Idempotency-Key اختياري)")
            .WithDescription("201 { id, text, authorName, createdAt, mine } وسطر نشاط delivery؛ نفس المفتاح ← 200 نفس الملاحظة مع Idempotent-Replay: true. النص 1..500 وإلا 400 FieldNote.Invalid. مهمة فريق تاني ← 404.");
}
