using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Contacts.Queries.GetContactById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Contacts.GetContactById;

internal sealed class GetContactByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("contacts/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetContactByIdQuery(id), ct)).ToETagResult(response, c => c.Version))
            .RequireAuthorization(Permissions.ContactsView)
            .WithTags(CrmTags.Contacts)
            .WithSummary("جهة اتصال واحدة (contacts.view، ETag)");
}
