using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Queries.GetServiceTicketById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.ServiceTickets.GetServiceTicketById;

internal sealed class GetServiceTicketByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("service-tickets/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetServiceTicketByIdQuery(id), ct)).ToETagResult(response, t => t.Version))
            .RequireAuthorization(Permissions.AftersalesView)
            .WithTags(AftersalesTags.ServiceTickets)
            .WithSummary("طلب صيانة واحد (aftersales.view، ETag)")
            .WithDescription("404 ServiceTicket.NotFound.");
}
