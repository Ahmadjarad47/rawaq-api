using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Contacts.Queries.GetContacts;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Contacts.GetContacts;

internal sealed class GetContactsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("contacts", async (string? q, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetContactsQuery(q, page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.ContactsView)
            .WithTags(CrmTags.Contacts)
            .WithSummary("دفتر جهات الاتصال بالاسم (contacts.view). q بالاسم والهاتف (لا يُخزَّن بالكاش)");
}
