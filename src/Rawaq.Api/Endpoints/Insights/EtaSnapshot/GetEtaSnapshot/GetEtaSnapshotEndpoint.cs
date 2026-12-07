using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.EtaSnapshot.Queries.GetEtaSnapshot;

namespace Rawaq.Api.Endpoints.Insights.EtaSnapshot.GetEtaSnapshot;

internal sealed class GetEtaSnapshotEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("public/eta-snapshot", async (HttpContext http, IClock clock, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetEtaSnapshotQuery(clock.Today), ct)).ToHashedResult(http, "public, max-age=30"))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicRead)
            .WithTags(InsightsTags.Public)
            .WithSummary("لقطة تقدير موعد التسليم (مجهول): مفاتيح المواد وأرقام مجمّعة فقط، بلا أسعار ولا عملاء ولا طلبات")
            .WithDescription("{ today, stock:{materialKey:qty}, minStock:{materialKey:min}, openOrdersLoad, stations:{cutting,assembly,finishing,packing}, minutesPerDoor:{…}, workingDays:[0..6], hoursPerDay, planning:{efficiencyPct, setupMinutesPerOrder, waitHours, reworkPct, deliveryDays, bigOrderDoors, bigOrderDeliveryDays, minLeadDays, defaultSupplierLeadDays}, leadDays:{materialKey:days}, boms:{productId:{refWidth, refHeight, minutes:{…}, lines:[{key, qty, color, scalesWithArea}]}} }. مفتاح المادة = materialKey أو id الصنف. ETag من المحتوى و304، Cache-Control: public, max-age=30. مخزّن 60 ثانية.");
}
