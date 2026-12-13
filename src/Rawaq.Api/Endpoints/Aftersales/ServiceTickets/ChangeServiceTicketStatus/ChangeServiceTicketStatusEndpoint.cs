using Mediator;
using Rawaq.Api.Endpoints.Aftersales.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.ChangeServiceTicketStatus;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.ServiceTickets.ChangeServiceTicketStatus;

internal sealed class ChangeServiceTicketStatusEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("service-tickets/{id:guid}/status", async (Guid id, ChangeServiceTicketStatusRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ChangeServiceTicketStatusCommand(id, r.Status, r.ResolutionNote, r.ChargeAmount, version), ct)).ToETagResult(http.Response, t => t.Version))
            .RequireAuthorization(Permissions.AftersalesEdit)
            .WithTags(AftersalesTags.ServiceTickets)
            .WithSummary("تغيير حالة طلب الصيانة (aftersales.edit، If-Match): open|done|closed|cancelled")
            .WithDescription("done وclosed يحتاجان resolutionNote (3..500) وإلا 400 ServiceTicket.ResolutionRequired. المنتهي (done/closed/cancelled) لا يرجع: 409 ServiceTicket.InvalidTransition. chargeAmount اختياري لزيارة مدفوعة.");
}
