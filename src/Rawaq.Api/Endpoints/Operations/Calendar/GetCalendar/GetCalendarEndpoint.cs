using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Calendar.Queries.GetCalendar;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Calendar.GetCalendar;

internal sealed class GetCalendarEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("calendar", async (DateOnly? from, DateOnly? to, Guid? teamId, string? kind, string? status, IClock clock, IUserContext user, IPermissionResolver permissions, ISender sender, CancellationToken ct) =>
            {
                var visits = user.UserId is { } userId && await permissions.HasPermissionAsync(userId, Permissions.AftersalesView, ct);
                return (await sender.Send(new GetCalendarQuery(from, to, teamId, kind, status, visits, clock.Today), ct)).ToHttpResult();
            })
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Calendar)
            .WithSummary("تقويم التوصيل والتركيب وزيارات الصيانة (delivery.view): from وto معاً (حتى 42 يوماً، وبدونهم الأسبوع الحالي)، teamId، kind=delivery|installation|service، status=planned|on-the-way|done|failed")
            .WithDescription("{ from, to, today, visitsVisible, days:[{date, weekend, workDay, holiday?}], teams:[{id,name,nameEn,kind,active,capacity,members,jobsDone,onTime,onTimePct}], entries:[{type: job|visit, id, teamId, date, window, kind, status, orderId, orderNo, customerName, address, doors?, notes?, version, ticketNo?, doorCode?, inWarranty?}], load:[{teamId,date,count,capacity,over}] }. الزيارات لأصحاب aftersales.view فقط. الحمل يعدّ كل المهام غير الفاشلة والزيارات مهما كان الفلتر. النقل بالسحب = PUT /jobs/{id} (If-Match) أو POST /service-tickets/{id}/schedule. 400 Calendar.RangeInvalid. مخزّن 5 دقائق.");
}
