using Mediator;
using Rawaq.Api.Endpoints.Operations.Surveys.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Commands.UpdateTechSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.UpdateTechSurvey;

internal sealed class UpdateTechSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("tech/surveys/{id:guid}", async (Guid id, SurveyRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                if (!http.Request.TryReadIdempotencyKey(out var key, out var keyProblem))
                {
                    return keyProblem!;
                }

                return (await sender.Send(new UpdateTechSurveyCommand(
                        id, r.ClientId, r.CustomerId, r.QuoteId, r.ContactName, r.Phone, r.Address, r.City, r.VisitDate, r.TeamId, r.Surveyor, r.Notes, r.Openings, version, key), ct))
                    .ToTechResult(http.Response, s => s.Version);
            })
            .RequireAuthorization(Permissions.DeliveryEdit)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: تعديل مسودة قياس (delivery.edit، If-Match، Idempotency-Key اختياري) بقواعد 21 R7")
            .WithDescription("200 + ETag. فريق جديد لازم من فرقي (422 Tech.TeamNotYours). 409 Survey.NotEditable، 412، 428؛ قياس مش إلي ← 404. الإعادة بنفس المفتاح ← 200 مع Idempotent-Replay: true.");
}
