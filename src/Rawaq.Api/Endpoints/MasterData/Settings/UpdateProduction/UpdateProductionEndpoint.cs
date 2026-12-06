using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdateProduction;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateProduction;

internal sealed class UpdateProductionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/production", async (UpdateProductionRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateProductionCommand(new ProductionSettings(r.WorkingDays ?? [], r.HoursPerDay), version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("أيام وساعات العمل (If-Match بنسخة المستند). 400 Settings.ProductionInvalid مع failedRules: days, hours")
            .WithDescription("workingDays: 0 = الأحد ... 6 = السبت، بدون تكرار، يوم واحد على الأقل. hoursPerDay من 1 إلى 24 (خانة عشرية وحدة).");
}
