using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Holidays.Queries.GetHolidays;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Holidays.GetHolidays;

internal sealed class GetHolidaysEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("holidays", async (DateOnly? from, DateOnly? to, IClock clock, ISender sender, CancellationToken ct) =>
            {
                var year = clock.Today.Year;
                return (await sender.Send(new GetHolidaysQuery(from ?? new DateOnly(year, 1, 1), to ?? new DateOnly(year, 12, 31)), ct)).ToHttpResult();
            })
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Calendar)
            .WithSummary("العطل الرسمية (delivery.view): from وto (السنة الحالية افتراضياً، حتى 400 يوم)")
            .WithDescription("[{ id, date, name, nameEn, version }] بترتيب التاريخ. العطلة تحذير بالتقويم ولا تمنع المهام. مخزّنة 5 دقائق.");
}
