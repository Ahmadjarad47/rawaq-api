using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Common;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Queries.GetServiceTickets;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.ServiceTickets.GetServiceTickets;

internal sealed class GetServiceTicketsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("service-tickets", async (
                string? status, Guid? teamId, DateOnly? from, DateOnly? to, bool? inWarranty, string? q, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetServiceTicketsQuery(new ServiceTicketFilter(status, teamId, from, to, inWarranty, q), page ?? 1, pageSize ?? 50), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.AftersalesView)
            .WithTags(AftersalesTags.ServiceTickets)
            .WithSummary("طلبات الصيانة (aftersales.view). status: open|scheduled|done|closed|cancelled|all، teamId، from وto (تاريخ الزيارة)، inWarranty، q")
            .WithDescription("كل صف: id, no, status, orderId, orderNo, customerName, doorCode, contactName, contactPhone, visitDate, visitWindow, teamName, inWarranty, createdAt. الأحدث أولاً.");
}
