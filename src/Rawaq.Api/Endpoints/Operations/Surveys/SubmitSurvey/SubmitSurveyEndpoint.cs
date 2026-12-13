using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Commands.SubmitSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.SubmitSurvey;

internal sealed class SubmitSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("surveys/{id:guid}/submit", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new SubmitSurveyCommand(id, version), ct)).ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("تقديم القياس (quotes.edit، If-Match): من المسودة، فتحة واحدة على الأقل وكل المقاسات ضمن الحدود")
            .WithDescription("409 Survey.NotDraft. 422 Survey.NoOpenings / Survey.SizeOutOfRange مع openings: أرقام الفتحات خارج الحدود.");
}
