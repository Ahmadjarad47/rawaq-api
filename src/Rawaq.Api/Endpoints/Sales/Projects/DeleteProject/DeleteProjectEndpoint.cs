using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Projects.Commands.DeleteProject;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Projects.DeleteProject;

internal sealed class DeleteProjectEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("contract-projects/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteProjectCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.OrdersDelete)
            .WithTags(SalesTags.Projects)
            .WithSummary("حذف مشروع (orders.delete، If-Match): بدون طلبات فقط (409 Project.InUse + usage)")
            .WithDescription("204 عند النجاح. المشروع اللي إله طلبات ما بينحذف حتى لو الطلبات ملغاة.");
}
