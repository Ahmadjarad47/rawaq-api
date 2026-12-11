using Mediator;
using Rawaq.Api.Endpoints.Sales.Projects.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Projects.Commands.UpdateProject;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Projects.UpdateProject;

internal sealed class UpdateProjectEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("contract-projects/{id:guid}", async (Guid id, ProjectRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateProjectCommand(id, r.CustomerId, r.Name, r.Site, r.RetentionPercent, r.RetentionMonths, r.ExpectedHandover, r.Notes, version), ct))
                        .ToETagResult(http.Response, p => p.Version))
            .RequireAuthorization(Permissions.OrdersEdit)
            .WithTags(SalesTags.Projects)
            .WithSummary("تعديل مشروع (orders.edit، If-Match)")
            .WithDescription("تغيير العميل ممنوع إذا للمشروع طلبات (409 Project.HasOrders)، وتعديل نسبة الحجز ممنوع بعد فك المحتجزات (409 Project.RetentionReleased).");
}
