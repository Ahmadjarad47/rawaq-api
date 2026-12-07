using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Customers.Queries.GetCustomerStats;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Customers.GetCustomerStats;

internal sealed class GetCustomerStatsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("customers/{id:guid}/stats", async (Guid id, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetCustomerStatsQuery(id), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.CustomersView)
            .WithTags(CrmTags.Customers)
            .WithSummary("إحصائيات العميل (customers.view): orders, total, paid, outstanding");
}
