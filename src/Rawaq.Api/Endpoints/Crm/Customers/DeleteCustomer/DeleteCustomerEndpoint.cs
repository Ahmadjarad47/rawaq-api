using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Customers.Commands.DeleteCustomer;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Customers.DeleteCustomer;

internal sealed class DeleteCustomerEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("customers/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteCustomerCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.CustomersDelete)
            .WithTags(CrmTags.Customers)
            .WithSummary("حذف عميل (customers.delete، If-Match). اللي عنده طلبات: 409 Customer.InUse مع usage");
}
