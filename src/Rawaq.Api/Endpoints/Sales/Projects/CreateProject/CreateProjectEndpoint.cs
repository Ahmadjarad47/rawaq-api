using Mediator;
using Rawaq.Api.Endpoints.Sales.Projects.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Projects.Commands.CreateProject;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Projects.CreateProject;

internal sealed class CreateProjectEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("contract-projects", async (ProjectRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateProjectCommand(r.CustomerId, r.Name, r.Site, r.RetentionPercent, r.RetentionMonths, r.ExpectedHandover, r.Notes), ct))
                    .ToCreatedETagResult(response, p => p.Version, p => "/api/v1/contract-projects/" + p.Id))
            .RequireAuthorization(Permissions.OrdersCreate)
            .WithTags(SalesTags.Projects)
            .WithSummary("إنشاء مشروع مقاول (orders.create): active، الرقم PRJ-YYYY-NNN، ونشاط project")
            .WithDescription("العميل موجود ونشط (422 Project.CustomerNotFound / CustomerInactive). بدون retentionPercent بياخد حجز العميل الافتراضي من شروط المقاول، وبدون retentionMonths: 12. 400 Project.Invalid مع failedRules: customer, name, site, notes, retentionPercent, retentionMonths.");
}
