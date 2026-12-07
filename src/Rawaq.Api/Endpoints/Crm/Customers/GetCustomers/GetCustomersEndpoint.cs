using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Customers.Common;
using Rawaq.Application.Features.Crm.Customers.Queries.GetCustomers;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Customers.GetCustomers;

internal sealed class GetCustomersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("customers", async (
                string? q, string? type, string? status, string? sort, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetCustomersQuery(new CustomerFilter(q, type, status, sort), page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.CustomersView)
            .WithTags(CrmTags.Customers)
            .WithSummary("قائمة العملاء بإحصائيات الطلبات (customers.view). status: active|inactive|all، sort: name|created|orders|total|outstanding")
            .WithDescription("q بالاسم والهاتف والمدينة والإيميل (لا يُخزَّن بالكاش). كل صف فيه orders, total, paid, outstanding, version.");
}
