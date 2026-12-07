using Mediator;
using Rawaq.Api.Endpoints.Crm.Customers.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Customers.Commands.UpdateCustomer;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Customers.UpdateCustomer;

internal sealed class UpdateCustomerEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("customers/{id:guid}", async (Guid id, CustomerRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateCustomerCommand(id, r.Name, r.Type, r.Phone, r.Email, r.City, r.Status, r.Notes, version), ct))
                        .ToETagResult(http.Response, x => x.Version))
            .RequireAuthorization(Permissions.CustomersEdit)
            .WithTags(CrmTags.Customers)
            .WithSummary("تعديل عميل (customers.edit، If-Match). التعطيل بـ status=inactive");
}
