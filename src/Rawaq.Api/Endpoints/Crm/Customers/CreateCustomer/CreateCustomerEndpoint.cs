using Mediator;
using Rawaq.Api.Endpoints.Crm.Customers.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Customers.Commands.CreateCustomer;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Customers.CreateCustomer;

internal sealed class CreateCustomerEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("customers", async (CustomerRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateCustomerCommand(r.Name, r.Type, r.Phone, r.Email, r.City, r.Status, r.Notes), ct))
                    .ToCreatedETagResult(response, x => x.Version, x => "/api/v1/customers/" + x.Id))
            .RequireAuthorization(Permissions.CustomersCreate)
            .WithTags(CrmTags.Customers)
            .WithSummary("إضافة عميل (customers.create) مع سطر نشاط customer")
            .WithDescription("الاسم مطلوب (150)، الهاتف 7 أرقام على الأقل، الإيميل اختياري، type كود نوع عميل فعّال (422 Customer.TypeUnknown / TypeInactive). الهاتف غير فريد.");
}
