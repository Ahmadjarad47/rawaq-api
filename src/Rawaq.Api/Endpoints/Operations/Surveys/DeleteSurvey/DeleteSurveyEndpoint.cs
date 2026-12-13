using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Commands.DeleteSurvey;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.DeleteSurvey;

internal sealed class DeleteSurveyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("surveys/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteSurveyCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.QuotesEdit)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("حذف قياس مسودة أو ملغى (quotes.edit، If-Match)")
            .WithDescription("204. 409 Survey.NotDeletable لغير المسودة والملغى.");
}
