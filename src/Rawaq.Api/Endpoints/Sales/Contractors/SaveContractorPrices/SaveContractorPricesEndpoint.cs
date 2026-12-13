using Mediator;
using Rawaq.Api.Endpoints.Sales.Contractors.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Contractors.Commands.SaveContractorPrices;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Contractors.SaveContractorPrices;

internal sealed class SaveContractorPricesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("customers/{id:guid}/contractor/prices", async (Guid id, ContractorPricesRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                var version = http.Request.ReadOptionalIfMatch(out var problem);
                if (problem is not null)
                {
                    return problem;
                }

                var result = await sender.Send(new SaveContractorPricesCommand(id, r.Prices, version), ct);
                if (result.IsSuccess && result.Value.Terms is { } terms)
                {
                    http.Response.SetETag(terms.Version);
                }

                return result.IsFailure ? result.Error.ToProblem() : Results.Ok(result.Value);
            })
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Contractors)
            .WithSummary("استبدال قائمة الأسعار الثابتة كاملة (orders.edit، If-Match بنسخة الشروط: 428 بدونه، 412 قديم)")
            .WithDescription("حتى 500 سطر بدون تكرار منتج، السعر أكبر من صفر وحتى 99999.999 (400 Contractor.PriceInvalid)، منتج غير موجود 422 Contractor.ProductNotFound. الطلبات والعروض الموجودة ما بتتغيّر. عميل بلا شروط بينشأ له شروط افتراضية بنفس الحفظ.");
}
