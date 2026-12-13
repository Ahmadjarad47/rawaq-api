using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviewById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.Reviews.GetReviewById;

internal sealed class GetReviewByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("reviews/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetReviewByIdQuery(id), ct)).ToETagResult(response, r => r.Version))
            .RequireAuthorization(Permissions.AftersalesView)
            .WithTags(AftersalesTags.Reviews)
            .WithSummary("تقييم واحد (aftersales.view، ETag) مع publicUrl")
            .WithDescription("404 Review.NotFound.");
}
