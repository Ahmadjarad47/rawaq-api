using Mediator;
using Rawaq.Api.Endpoints.Crm.Contacts.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Contacts.Commands.UpdateContact;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Contacts.UpdateContact;

internal sealed class UpdateContactEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("contacts/{id:guid}", async (Guid id, ContactRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateContactCommand(id, r.Name, r.Phone, r.Role, r.Company, r.Notes, version), ct))
                        .ToETagResult(http.Response, x => x.Version))
            .RequireAuthorization(Permissions.ContactsEdit)
            .WithTags(CrmTags.Contacts)
            .WithSummary("تعديل جهة اتصال (contacts.edit، If-Match)");
}
