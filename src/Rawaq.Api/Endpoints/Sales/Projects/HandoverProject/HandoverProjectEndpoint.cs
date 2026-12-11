using Mediator;
using Rawaq.Api.Endpoints.Sales.Projects.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Projects.Commands.HandoverProject;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Projects.HandoverProject;

internal sealed class HandoverProjectEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("contract-projects/{id:guid}/handover", async (Guid id, HandoverRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new HandoverProjectCommand(id, r.On, version), ct)).ToETagResult(http.Response, p => p.Version))
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Projects)
            .WithSummary("تسليم المشروع (orders.edit، If-Match): من active بس، بتاريخ ليس في المستقبل")
            .WithDescription("409 Project.NotActive، 400 Project.HandoverInFuture. بيثبّت handedOverOn وتاريخ استحقاق المحتجز = التاريخ + retentionMonths.");
}
