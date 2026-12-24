using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateTracking;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateTracking;

internal sealed class UpdateTrackingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/tracking", async (UpdateTrackingRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateTrackingCommand(new TrackingSettings(r.MsgCreated, r.MsgReady, r.MsgScheduled, r.MsgInstalled, r.ShowBalance, r.MsgProduction, r.MsgQuality, r.MsgDelivered), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("إعدادات تتبّع الطلب (setup.edit، If-Match بنسخة المستند)")
            .WithDescription("msgCreated، msgProduction، msgQuality، msgReady، msgDelivered، msgScheduled، msgInstalled (رسائل العميل التلقائية) وshowBalance (عرض حالة الدفع والمتبقي بالصفحة العامة). الرد SettingsResponse وفيه tracking.");
}
