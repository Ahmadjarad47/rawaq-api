using Mediator;
using Rawaq.Api.Endpoints.Aftersales.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.ServiceTickets.Commands.ScheduleServiceTicket;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.ServiceTickets.ScheduleServiceTicket;

internal sealed class ScheduleServiceTicketEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("service-tickets/{id:guid}/schedule", async (Guid id, ScheduleServiceTicketRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ScheduleServiceTicketCommand(id, r.VisitDate, r.VisitWindow, r.TeamId, version), ct)).ToETagResult(http.Response, t => t.Version))
            .RequireAuthorization(Permissions.AftersalesEdit)
            .WithTags(AftersalesTags.ServiceTickets)
            .WithSummary("جدولة زيارة صيانة (aftersales.edit، If-Match): visitDate وvisitWindow (am|pm) وteamId")
            .WithDescription("يصلح للمفتوح وإعادة الجدولة. 400 ServiceTicket.ScheduleInvalid (تاريخ قبل اليوم أو يوم عطلة)، 409 Team.Inactive، 409 ServiceTicket.InvalidTransition.");
}
