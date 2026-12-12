using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.Reviews.Commands.RequestReview;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.Reviews.RequestReview;

internal sealed class RequestReviewEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("orders/{id:guid}/review-request", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RequestReviewCommand(id), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AftersalesCreate)
            .WithTags(AftersalesTags.Reviews)
            .WithSummary("إرسال (أو إعادة إرسال) طلب تقييم لطلب مركّب (aftersales.create)")
            .WithDescription("200 { reviewId, status, requestCount, publicUrl }. 409: Review.OrderNotInstalled (ليس بالمرحلة 5 أو ملغى)، Review.TooManyRequests (3 كحد أقصى)، Review.AlreadySubmitted، Review.NoRecipient (بلا هاتف صالح). الطلب القديم بلا صف تقييم يحصل على صف.");
}
