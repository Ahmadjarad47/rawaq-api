using Mediator;
using Rawaq.Api.Endpoints.Aftersales.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.UpdateServiceTicket;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.ServiceTickets.UpdateServiceTicket;

internal sealed class UpdateServiceTicketEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("service-tickets/{id:guid}", async (Guid id, UpdateServiceTicketRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateServiceTicketCommand(id, r.ContactName, r.ContactPhone, r.Description, r.InWarranty, r.ChargeAmount, r.StaffNote, version), ct))
                        .ToETagResult(http.Response, t => t.Version))
            .RequireAuthorization(Permissions.AftersalesEdit)
            .WithTags(AftersalesTags.ServiceTickets)
            .WithSummary("تعديل طلب صيانة (aftersales.edit، If-Match): الاتصال والوصف وضمن الضمان والمبلغ والملاحظة الداخلية")
            .WithDescription("409 ServiceTicket.ChargeInWarranty (مبلغ على زيارة ضمن الضمان)، 409 ServiceTicket.NotEditable للحالات النهائية.");
}
