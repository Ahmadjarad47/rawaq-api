using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Search.Global.Queries.SearchRecords;

namespace Rawaq.Api.Endpoints.Search.Global.SearchRecords;

internal sealed class SearchRecordsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("search", async (string? q, int? limit, string? types, HttpResponse response, ISender sender, CancellationToken ct) =>
            {
                // R12: personal data, always live: never stored by a browser or a proxy.
                response.Headers.CacheControl = "no-store";
                return (await sender.Send(new SearchRecordsQuery(q, limit, types), ct)).ToHttpResult();
            })
            .WithTags(SearchTags.Global)
            .WithSummary("بحث شامل (أي مستخدم مسجّل؛ كل مجموعة بصلاحية عرضها). q من 2 إلى 100 حرف، limit لكل مجموعة 1..10 (5)، types اختياري: orders,quotes,customers,contacts,products,stock-items,purchase-orders,vouchers,surveys,projects,service-tickets,door-units")
            .WithDescription("{ q, groups: [ { type, more, hits: [ { type, id, title, titleEn?, subtitle?, status?, route, match: exact|prefix|contains } ] } ] }. التطبيع العربي (الألف، الياء، التاء المربوطة، التشكيل، التطويل) والهاتف بأي صيغة. الترتيب: مطابق ثم يبدأ به ثم يحتويه؛ المجموعات التي فيها مطابق أولاً. بدون مبالغ. Cache-Control: no-store. 400 Search.Invalid مع failedRules: q, limit, types.");
}
