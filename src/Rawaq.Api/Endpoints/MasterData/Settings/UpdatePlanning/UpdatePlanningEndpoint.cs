using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.MasterData.Settings.Commands.UpdatePlanning;
using Rawaq.Domain.Identity;
using Rawaq.Domain.MasterData;

namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdatePlanning;

internal sealed class UpdatePlanningEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("settings/planning", async (UpdatePlanningRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdatePlanningCommand(
                            new PlanningSettings(
                                r.EfficiencyPct, r.SetupMinutesPerOrder, r.WaitHours, r.ReworkPct, r.DeliveryDays,
                                r.BigOrderDoors, r.BigOrderDeliveryDays, r.MinLeadDays, r.DefaultSupplierLeadDays),
                            version), ct))
                        .ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MasterDataTags.Settings)
            .WithSummary("بيانات التخطيط لموعد التسليم (If-Match بنسخة المستند). 400 Settings.PlanningInvalid مع failedRules")
            .WithDescription("efficiencyPct 50..100، reworkPct 0..50، waitHours 0..240، setupMinutesPerOrder 0..1440، deliveryDays 0..30، bigOrderDoors 1..10000، bigOrderDeliveryDays من deliveryDays إلى 30، minLeadDays 0..120، defaultSupplierLeadDays 0..365. failedRules: efficiency, setup, wait, rework, delivery, bigOrderDoors, bigOrderDelivery, minLead, supplierLead.");
}
