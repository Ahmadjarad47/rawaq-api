using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.DeleteServiceTicket;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.ServiceTickets.DeleteServiceTicket;

internal sealed class DeleteServiceTicketEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("service-tickets/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteServiceTicketCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AftersalesDelete)
            .WithTags(AftersalesTags.ServiceTickets)
            .WithSummary("حذف طلب صيانة (aftersales.delete، If-Match): المفتوح أو الملغى الذي لا زيارة له")
            .WithDescription("204. 409 ServiceTicket.NotDeletable.");
}
