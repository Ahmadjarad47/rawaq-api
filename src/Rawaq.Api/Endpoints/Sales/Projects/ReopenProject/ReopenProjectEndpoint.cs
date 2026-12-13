using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Projects.Commands.ReopenProject;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Projects.ReopenProject;

internal sealed class ReopenProjectEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("contract-projects/{id:guid}/reopen", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ReopenProjectCommand(id, version), ct)).ToETagResult(http.Response, p => p.Version))
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Projects)
            .WithSummary("إعادة فتح مشروع مغلق (orders.edit، If-Match): بيرجع handed-over بدون تغيير بالأرقام")
            .WithDescription("409 Project.NotClosed لمشروع مش مغلق.");
}
