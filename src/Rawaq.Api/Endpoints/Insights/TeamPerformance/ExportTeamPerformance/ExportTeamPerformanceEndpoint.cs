using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Insights.TeamPerformance.Queries.ExportTeamPerformance;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.TeamPerformance.ExportTeamPerformance;

internal sealed class ExportTeamPerformanceEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/teams/export", async (DateOnly? from, DateOnly? to, string? kind, string? format, IClock clock, IUserContext user, IPermissionResolver permissions, ISender sender, CancellationToken ct) =>
            {
                var today = clock.Today;
                var query = new ExportTeamPerformanceQuery(from ?? new DateOnly(today.Year, today.Month, 1), to ?? today, kind, format, await CommissionAccess.CanSeeAsync(user, permissions, ct), today);
                return (await sender.Send(query, ct)).ToExportResult();
            })
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(InsightsTags.Delivery)
            .WithSummary("تصدير أداء الفرق CSV أو Excel (format=xlsx) (delivery.view) بنفس فترة وفلتر الشاشة")
            .WithDescription("Excel مصمّم بورقتين: «الملخّص» (عنوان مدموج، رأس مجمّد مع فلتر، نسبة الالتزام رقم بصيغة 0.0% ملوّن أخضر من 90 وبرتقالي من 75 وأحمر تحتها، التقييم 0.0 مع نجمة، مجاميع SUBTOTAL لكل نوع وللكل) و«المهمات» (حتى 10,000). عمود العمولة بدون accounting.view لا يظهر.");
}
