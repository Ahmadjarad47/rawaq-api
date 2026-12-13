using Mediator;
using Rawaq.Api.Endpoints.Sales.Contractors.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Contractors.Commands.SaveContractorTerms;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Contractors.SaveContractorTerms;

internal sealed class SaveContractorTermsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("customers/{id:guid}/contractor/terms", async (Guid id, ContractorTermsRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                var version = http.Request.ReadOptionalIfMatch(out var problem);
                if (problem is not null)
                {
                    return problem;
                }

                return (await sender.Send(new SaveContractorTermsCommand(id, r.DiscountPercent, r.DefaultRetentionPercent, r.PaymentTermsDays, r.Notes, version), ct))
                    .ToUpsertResult(http.Response, t => t.Version, _ => $"/api/v1/customers/{id}/contractor");
            })
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Contractors)
            .WithSummary("حفظ شروط المقاول (orders.edit، upsert): أول مرة 201 (بدون If-Match أو If-None-Match: *)، بعدها 200 مع If-Match (428 بدونه، 412 قديم)")
            .WithDescription("400 Contractor.TermsInvalid مع failedRules: discount, retention, days, notes. العميل غير موجود 404 Customer.NotFound.");
}
