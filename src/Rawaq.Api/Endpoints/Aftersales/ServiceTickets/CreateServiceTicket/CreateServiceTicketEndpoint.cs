using Mediator;
using Rawaq.Api.Endpoints.Aftersales.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.CreateServiceTicket;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.ServiceTickets.CreateServiceTicket;

internal sealed class CreateServiceTicketEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("service-tickets", async (CreateServiceTicketRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateServiceTicketCommand(r.OrderId, r.DoorUnitId, r.ContactName, r.ContactPhone, r.Description), ct))
                    .ToCreatedETagResult(response, t => t.Version, t => "/api/v1/service-tickets/" + t.Id))
            .RequireAuthorization(Permissions.AftersalesCreate)
            .WithTags(AftersalesTags.ServiceTickets)
            .WithSummary("طلب صيانة من الإدارة (aftersales.create): رقم SRV-YYYY-NNNNN، 201 + Location + ETag")
            .WithDescription("الاسم والهاتف الافتراضيان من العميل. 409 ServiceTicket.OrderNotInstalled (ملغى أو لم يُركَّب)، 400 DoorUnit.NotInOrder، 409 ServiceTicket.AlreadyOpen (للباب طلب قائم)، 400 ServiceTicket.Invalid مع failedRules: name, phone, description.");
}
