using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.Reviews.Common;
using Rawaq.Application.Features.Aftersales.Reviews.Queries.GetReviews;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.Reviews.GetReviews;

internal sealed class GetReviewsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("reviews", async (
                string? status, int? rating, Guid? teamId, DateOnly? from, DateOnly? to, string? q, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetReviewsQuery(new ReviewFilter(status, rating, teamId, from, to, q), page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AftersalesView)
            .WithTags(AftersalesTags.Reviews)
            .WithSummary("التقييمات (aftersales.view). status: pending|requested|submitted|approved|hidden|all، rating، teamId، from وto (يوم الإرسال)، q")
            .WithDescription("كل صف: id, orderId, orderNo, customerName, teamName, status, rating, comment, consentPublish, requestedAt, submittedAt, noPhone. الأحدث أولاً.");
}
