using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Queries.GetTechAgenda;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.GetTechAgenda;

internal sealed class GetTechAgendaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("tech/agenda", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetTechAgendaQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: أجندتي (delivery.view): مهام فرقي وزياراتها من اليوم−7 لليوم+14")
            .WithDescription("{ date, from, to, today:[AgendaItem], upcoming:[…] (تصاعدي), recent:[…] (الأحدث أولاً) }. الزيارات (scheduled/done) لأصحاب aftersales.view بس. AgendaItem = { type: job|visit, id, kind, status, date, window, teamId, teamName, teamNameEn, orderId, orderNo, ticketNo?, doorCode?, customerName, phone?, address, doors?, notes?, version }.");
}
