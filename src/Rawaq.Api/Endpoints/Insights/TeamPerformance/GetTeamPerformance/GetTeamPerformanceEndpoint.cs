using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.TeamPerformance.Queries.GetTeamPerformance;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.TeamPerformance.GetTeamPerformance;

internal sealed class GetTeamPerformanceEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/teams", async (DateOnly? from, DateOnly? to, string? kind, HttpContext http, IClock clock, IUserContext user, IPermissionResolver permissions, ISender sender, CancellationToken ct) =>
            {
                var today = clock.Today;
                var query = new GetTeamPerformanceQuery(from ?? new DateOnly(today.Year, today.Month, 1), to ?? today, kind, await CommissionAccess.CanSeeAsync(user, permissions, ct), today);
                return (await sender.Send(query, ct)).ToHashedResult(http, PublicResults.PrivateCacheControl);
            })
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(InsightsTags.Delivery)
            .WithSummary("أداء الفرق والعمولة (delivery.view): from وto (من أول الشهر إلى اليوم افتراضياً، حتى 366 يوماً)، kind=delivery|installation")
            .WithDescription("{ from, to, workDays, commissionVisible, teams:[{ teamId, name, nameEn, kind, active, members, jobsDone, onTime, onTimePct, planned, rescheduled, failed, failEvents, perWorkDay, tickets:{total,inWarranty}?, rating:{avg,count}?, commission? }], totals:{ all, delivery, installation } }. المنجزة بتاريخ الإنجاز (توقيت الكويت)، بالموعد = أُنجزت في أول تاريخ انحطّت عليه أو قبله. commission وcommissionVisible بدون accounting.view = null/false. tickets لفرق التركيب فقط، وrating null بدون تقييمات. 400 Report.RangeInvalid. ETag و304. مخزّن 10 دقائق.");
}
