using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateMessaging;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateMessaging;

internal sealed class UpdateMessagingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/messaging", async (UpdateMessagingRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateMessagingCommand(new MessagingSettings(r.DailyTasksHour, r.DigestEnabled, r.DigestEmail, r.CustomerMessageLang), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("إعدادات التنبيهات والملخص (setup.edit، If-Match بنسخة المستند). 400 Settings.MessagingInvalid مع failedRules")
            .WithDescription("dailyTasksHour 0..23 (بتوقيت الكويت)، digestEnabled، digestEmail، customerMessageLang ar|en. failedRules: dailyTasksHour, customerMessageLang. الرد SettingsResponse وفيه messaging.whatsappEnabled/emailEnabled للقراءة فقط.");
}
