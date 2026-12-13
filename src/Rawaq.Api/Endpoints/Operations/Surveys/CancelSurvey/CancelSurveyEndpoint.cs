using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Commands.CancelSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.CancelSurvey;

internal sealed class CancelSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("surveys/{id:guid}/cancel", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new CancelSurveyCommand(id, version), ct)).ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("إلغاء قياس مسودة أو مقدَّم (quotes.edit، If-Match)")
            .WithDescription("409 Survey.NotCancellable.");
}
