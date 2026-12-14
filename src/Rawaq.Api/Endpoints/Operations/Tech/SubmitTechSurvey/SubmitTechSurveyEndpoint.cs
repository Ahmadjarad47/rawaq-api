using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Commands.SubmitTechSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.SubmitTechSurvey;

internal sealed class SubmitTechSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("tech/surveys/{id:guid}/submit", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                if (!http.Request.TryReadIdempotencyKey(out var key, out var keyProblem))
                {
                    return keyProblem!;
                }

                return (await sender.Send(new SubmitTechSurveyCommand(id, version, key), ct)).ToTechResult(http.Response, s => s.Version);
            })
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: تقديم قياس للمكتب (delivery.edit، If-Match، Idempotency-Key اختياري) بقواعد 21 R8")
            .WithDescription("200 + ETag. 409 Survey.NotDraft، 422 Survey.NoOpenings / Survey.SizeOutOfRange، 412، 428؛ قياس مش إلي ← 404. الإعادة بنفس المفتاح ← 200 مع Idempotent-Replay: true.");
}
