using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Crm.Contacts.Commands.DeleteContact;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Crm.Contacts.DeleteContact;

internal sealed class DeleteContactEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("contacts/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteContactCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.ContactsDelete)
            .WithTags(CrmTags.Contacts)
            .WithSummary("حذف جهة اتصال (contacts.delete، If-Match). حذف فعلي");
}
