using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Queries.GetServiceTicketCounts;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.ServiceTickets.GetServiceTicketCounts;

internal sealed class GetServiceTicketCountsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("service-tickets/counts", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetServiceTicketCountsQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AftersalesView)
            .WithTags(AftersalesTags.ServiceTickets)
            .WithSummary("عدد طلبات الصيانة بكل حالة (aftersales.view): open, scheduled, done, closed, cancelled, all")
            .WithDescription("لأزرار الحالات في الشاشة.");
}
