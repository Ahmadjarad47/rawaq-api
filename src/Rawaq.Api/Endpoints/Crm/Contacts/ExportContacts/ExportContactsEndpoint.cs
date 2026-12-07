using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Contacts.Queries.ExportContacts;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Contacts.ExportContacts;

internal sealed class ExportContactsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("contacts/export", async (string? q, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ExportContactsQuery(q), ct)).ToCsvResult())
            .RequireAuthorization(Permissions.ContactsExport)
            .WithTags(CrmTags.Contacts)
            .WithSummary("تصدير جهات الاتصال CSV (contacts.export): name, phone, role, company, notes");
}
