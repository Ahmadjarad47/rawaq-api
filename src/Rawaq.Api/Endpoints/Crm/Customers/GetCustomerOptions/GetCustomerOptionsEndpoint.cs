using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Customers.Queries.GetCustomerOptions;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Customers.GetCustomerOptions;

internal sealed class GetCustomerOptionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("customers/options", async (string? q, int? limit, Guid? includeId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetCustomerOptionsQuery(q, limit, includeId), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.CustomersView)
            .WithTags(CrmTags.Customers)
            .WithSummary("قائمة اختيار العميل لنموذج الطلب (customers.view): النشطين + includeId، limit حتى 50")
            .WithDescription("الرد: [{ id, name, phone, status }].");
}
