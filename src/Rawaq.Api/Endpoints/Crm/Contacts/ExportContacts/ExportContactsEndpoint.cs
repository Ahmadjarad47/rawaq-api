using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Contacts.Queries.ExportContacts;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Contacts.ExportContacts;

internal sealed class ExportContactsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("contacts/export", async (string? q, string? format, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ExportContactsQuery(q, format), ct)).ToExportResult())
            .RequireAuthorization(Permissions.ContactsExport)
            .WithTags(CrmTags.Contacts)
            .WithSummary("تصدير جهات الاتصال CSV أو Excel (format=xlsx) (contacts.export): name, phone, role, company, notes");
}
