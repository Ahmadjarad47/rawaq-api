using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateFiles;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateFiles;

internal sealed class UpdateFilesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/files", async (UpdateFilesRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateFilesCommand(new FileSettings(r.RequireDeliverySignature, r.RequireInstallationSignature, r.PublicPhotoLimit), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("إعدادات المرفقات (setup.edit، If-Match بنسخة المستند). 400 Settings.FilesInvalid مع failedRules")
            .WithDescription("requireDeliverySignature وrequireInstallationSignature (إنجاز المهمة يطلب توقيع العميل)، publicPhotoLimit 0..10 (0 يوقف صور الزبون). الرد SettingsResponse وفيه files.");
}
