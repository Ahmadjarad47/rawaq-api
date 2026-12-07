using Mediator;
using Rawaq.Api.Endpoints.Crm.Contacts.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Contacts.Commands.CreateContact;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Contacts.CreateContact;

internal sealed class CreateContactEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("contacts", async (ContactRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateContactCommand(r.Name, r.Phone, r.Role, r.Company, r.Notes), ct))
                    .ToCreatedETagResult(response, x => x.Version, x => "/api/v1/contacts/" + x.Id))
            .RequireAuthorization(Permissions.ContactsCreate)
            .WithTags(CrmTags.Contacts)
            .WithSummary("إضافة جهة اتصال (contacts.create): الاسم مطلوب (120) والهاتف 7 أرقام على الأقل");
}
