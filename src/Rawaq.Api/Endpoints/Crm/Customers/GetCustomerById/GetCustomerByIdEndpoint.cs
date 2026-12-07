using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Customers.Queries.GetCustomerById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Customers.GetCustomerById;

internal sealed class GetCustomerByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("customers/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetCustomerByIdQuery(id), ct)).ToETagResult(response, c => c.Version))
            .RequireAuthorization(Permissions.CustomersView)
            .WithTags(CrmTags.Customers)
            .WithSummary("عميل واحد (customers.view، ETag)");
}
