using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Projects.Commands.CloseProject;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Projects.CloseProject;

internal sealed class CloseProjectEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("contract-projects/{id:guid}/close", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new CloseProjectCommand(id, version), ct)).ToETagResult(http.Response, p => p.Version))
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Projects)
            .WithSummary("إغلاق مشروع (orders.edit، If-Match): من handed-over بعد فك المحتجزات واكتمال الطلبات وسداد المتبقي")
            .WithDescription("409 Project.CannotClose مع reasons: retention, orders, due. مشروع غير مُسلَّم 409 Project.NotHandedOver.");
}
