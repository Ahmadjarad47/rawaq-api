using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Insights.MarginWatch.Common;
using Rawaq.Application.Features.Insights.MarginWatch.Queries.ExportMarginWatch;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Insights.MarginWatch.ExportMarginWatch;

internal sealed class ExportMarginWatchEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("insights/margin-watch/export", async (string? kind, decimal? maxMargin, string? sort, string? format, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ExportMarginWatchQuery(new MarginWatchFilter(kind, maxMargin, sort), format), ct)).ToExportResult())
            .RequireAuthorization(Permissions.AccountingView)
            .WithTags(InsightsTags.Accounting)
            .WithSummary("تصدير تنبيه الهامش CSV أو Excel (format=xlsx) (accounting.view) بنفس فلاتر وفرز القائمة، حد 10,000 صف")
            .WithDescription("ملف مصمّم (عنوان مدموج، رأس مجمّد، الهامش رقم بصيغة 0.00% ملوّن برتقالي/أحمر، صف مجاميع SUBTOTAL للخسارة). الأعمدة: kind,no,customer,product,color,size,qty,price,cost,margin,marginBefore,loss,reason.");
}
