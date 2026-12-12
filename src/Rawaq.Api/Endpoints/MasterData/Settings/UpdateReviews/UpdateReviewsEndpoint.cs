using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateReviews;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateReviews;

internal sealed class UpdateReviewsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/reviews", async (UpdateReviewsRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateReviewsCommand(new ReviewSettings(r.Enabled, r.DelayDays, r.LinkValidDays, r.GoogleReviewUrl), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("إعدادات التقييمات (setup.edit، If-Match بنسخة المستند). 400 Settings.ReviewsInvalid مع failedRules")
            .WithDescription("enabled، delayDays 0..14، linkValidDays 7..180، googleReviewUrl اختياري بـ https:// وحتى 300 حرف. الرد SettingsResponse وفيه reviews.");
}
