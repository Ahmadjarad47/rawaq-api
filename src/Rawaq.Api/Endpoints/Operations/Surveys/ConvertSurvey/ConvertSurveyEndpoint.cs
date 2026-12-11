using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Commands.ConvertSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.ConvertSurvey;

internal sealed class ConvertSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("surveys/{id:guid}/convert", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ConvertSurveyCommand(id, version), ct)).ToETagResult(http.Response, r => r.Survey.Version))
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("تحويل القياس المقدَّم إلى عرض سعر أو أكثر (quotes.edit، If-Match): الفتحات المتطابقة سطر واحد بكمية، وأكثر من 10 أسطر تنقسم لعدة عروض بمعاملة واحدة")
            .WithDescription("200: { survey, quotes: [{ id, no, total, lines }] } مع ETag القياس. العروض source=survey والحالة contacted. 409 Survey.NotSubmitted / Survey.AlreadyConverted. 422 Survey.OpeningIncomplete مع openings: أرقام الفتحات بدون منتج فعّال أو لون.");
}
