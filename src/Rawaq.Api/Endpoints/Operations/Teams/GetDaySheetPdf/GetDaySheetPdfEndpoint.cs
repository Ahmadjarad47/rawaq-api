using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Teams.Queries.GetDaySheetPdf;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Teams.GetDaySheetPdf;

internal sealed class GetDaySheetPdfEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("teams/{id:guid}/day-sheet.pdf", async (Guid id, DateOnly? date, string? lang, IClock clock, IUserContext user, IPermissionResolver permissions, ISender sender, CancellationToken ct) =>
            {
                var visits = user.UserId is { } userId && await permissions.HasPermissionAsync(userId, Permissions.AftersalesView, ct);
                return (await sender.Send(new GetDaySheetPdfQuery(id, date ?? clock.Today, lang, visits), ct)).ToPdfResult();
            })
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.JobCards)
            .WithSummary("ورقة اليوم لفريق PDF (delivery.view): date (اليوم افتراضياً)، lang=ar|en")
            .WithDescription("day-sheet-YYYY-MM-DD.pdf: صفحة ملخص (الفريق، الأعضاء، العدد مقابل الطاقة، جدول المسار) ثم بطاقة شغل لكل مهمة (ما عدا الفاشلة). زيارات الصيانة بالجدول لأصحاب aftersales.view. يوم فاضي = صفحة الملخص بس. 404 Team.NotFound، 400 Document.InvalidLang.");
}
