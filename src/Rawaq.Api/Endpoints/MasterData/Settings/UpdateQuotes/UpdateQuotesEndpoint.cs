using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateQuotes;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateQuotes;

internal sealed class UpdateQuotesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/quotes", async (UpdateQuotesRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateQuotesCommand(new QuoteSettings(r.QuoteValidDays, r.QuoteFollowupDays, r.QuoteExpiringDays, r.QuoteReminderMax), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("إعدادات متابعة عروض الأسعار (setup.edit، If-Match بنسخة المستند). 400 Settings.QuotesInvalid مع failedRules")
            .WithDescription("quoteValidDays 1..90 (صلاحية العرض الجديد)، quoteFollowupDays 1..30 (أول متابعة وبين التواصلات)، quoteExpiringDays 0..14 (نافذة «بتنتهي قريباً»)، quoteReminderMax 0..5 (تذكيرات العميل لكل عرض). التغيير لا يمسّ العروض الموجودة. الرد SettingsResponse وفيه quotes:{ validDays, followupDays, expiringDays, reminderMax }.");
}
