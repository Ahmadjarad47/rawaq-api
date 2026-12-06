using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateSizes;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateSizes;

internal sealed class UpdateSizesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/sizes", async (UpdateSizesRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateSizesCommand(r.Sizes ?? new SizeLimits(0, 0, 0, 0), r.Presets ?? [], version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("حدود المقاسات والمقاسات الجاهزة (If-Match بنسخة المستند). 400 Settings.SizesInvalid مع failedRules")
            .WithDescription("failedRules: range (قيمة غير موجبة)، order (الأدنى ≥ الأعلى)، preset (مقاس جاهز برّا الحدود)، count (أكتر من 20).");
}
