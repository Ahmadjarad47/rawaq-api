using Mediator;
using Rawaq.Api.Endpoints.Aftersales.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.Reviews.Commands.ModerateReview;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.Reviews.ModerateReview;

internal sealed class ModerateReviewEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("reviews/{id:guid}/moderation", async (Guid id, ModerateReviewRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ModerateReviewCommand(id, r.Action, r.Note, version), ct)).ToETagResult(http.Response, x => x.Version))
            .RequireAuthorization(Permissions.AftersalesEdit)
            .WithTags(AftersalesTags.Reviews)
            .WithSummary("نشر تقييم أو إخفاؤه (aftersales.edit، If-Match): action = approve | hide، note اختيارية (300)")
            .WithDescription("approve لتقييم submitted أو hidden ومعه موافقة الزبون (وإلا 409 Review.NoConsent)؛ hide لـ submitted أو approved؛ غير ذلك 409 Review.InvalidTransition. الإدارة لا تعدّل نص الزبون ولا نجومه.");
}
