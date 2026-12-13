using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Surveys.Queries.GetSurveyById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Surveys.GetSurveyById;

internal sealed class GetSurveyByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("surveys/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetSurveyByIdQuery(id), ct)).ToETagResult(response, s => s.Version))
            .RequireAuthorization(Permissions.QuotesView)
            .WithTags(OperationsTags.Surveys)
            .WithSummary("قياس واحد (quotes.view، ETag) مع فتحاته والعروض الناتجة عنه")
            .WithDescription("كل فتحة: id, clientId, position, label, width, height, wallDepth, direction, productId, productName, productNameEn, color, accessoryCodes, qty, notes, outOfRange (المقاس خارج حدود الإعدادات). 404 Survey.NotFound.");
}
