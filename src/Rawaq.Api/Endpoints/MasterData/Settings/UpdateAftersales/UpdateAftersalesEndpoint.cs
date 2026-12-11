using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateAftersales;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateAftersales;

internal sealed class UpdateAftersalesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/aftersales", async (UpdateAftersalesRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateAftersalesCommand(new AftersalesSettings(r.WarrantyDefaultMonths, r.MaintenanceIntervalMonths), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("إعدادات ما بعد البيع (setup.edit، If-Match بنسخة المستند). 400 Settings.AftersalesInvalid مع failedRules")
            .WithDescription("warrantyDefaultMonths 0..120 (الافتراضي 12 لكل عائلة بلا مدة خاصة)، maintenanceIntervalMonths 0..60 (0 يوقف تذكير الصيانة). الرد SettingsResponse وفيه aftersales.");
}
