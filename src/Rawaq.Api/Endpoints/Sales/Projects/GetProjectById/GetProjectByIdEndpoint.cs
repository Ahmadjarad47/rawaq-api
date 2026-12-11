using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Projects.Queries.GetProjectById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Projects.GetProjectById;

internal sealed class GetProjectByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("contract-projects/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetProjectByIdQuery(id), ct)).ToETagResult(response, p => p.Version))
            .RequireAuthorization(Permissions.OrdersView)
            .WithTags(SalesTags.Projects)
            .WithSummary("مشروع واحد مع المجاميع والمحتجزات والمراحل (orders.view، ETag)")
            .WithDescription("حقول القائمة + notes, handedOverOn, retention {percent, months, held, dueOn, releasedOn, releasedAmount}, orders [{id, no, phase, stage, status, total, paid, due, invoiceNo}] (كل مرحلة = طلب)، createdAt.");
}
