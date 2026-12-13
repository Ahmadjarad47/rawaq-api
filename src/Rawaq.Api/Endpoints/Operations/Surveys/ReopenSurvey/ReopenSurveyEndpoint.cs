using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Commands.ReopenSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.ReopenSurvey;

internal sealed class ReopenSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("surveys/{id:guid}/reopen", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ReopenSurveyCommand(id, version), ct)).ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("إرجاع القياس المقدَّم للمسودة (quotes.edit، If-Match) قبل التحويل")
            .WithDescription("409 Survey.NotSubmitted.");
}
