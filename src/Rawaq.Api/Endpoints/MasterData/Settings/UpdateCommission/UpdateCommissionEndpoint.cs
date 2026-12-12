using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateCommission;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateCommission;

internal sealed class UpdateCommissionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/commission", async (UpdateCommissionRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateCommissionCommand(new CommissionSettings(r.DeliveryPerJob, r.InstallationPerJob), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.AccountingEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("أسعار عمولة الفرق (accounting.edit، If-Match بنسخة المستند). 400 Settings.CommissionInvalid مع failedRules")
            .WithDescription("deliveryPerJob وinstallationPerJob: مبلغ بالدينار لكل مهمة منجزة، من 0 إلى 999.999 بثلاث منازل (0 يعني بدون عمولة). failedRules: delivery, installation. الرد SettingsResponse وفيه commission:{deliveryPerJob, installationPerJob}.");
}
