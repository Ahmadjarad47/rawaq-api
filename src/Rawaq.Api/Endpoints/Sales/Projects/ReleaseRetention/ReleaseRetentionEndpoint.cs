using Mediator;
using Rawaq.Api.Endpoints.Sales.Projects.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Sales.Projects.Commands.ReleaseRetention;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Sales.Projects.ReleaseRetention;

internal sealed class ReleaseRetentionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("contract-projects/{id:guid}/release-retention", async (Guid id, ReleaseRetentionRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ReleaseRetentionCommand(id, r.On, r.Early, version), ct)).ToETagResult(http.Response, p => p.Version))
            .RequireAuthorization(Permissions.AccountingCreate)
            .WithTags(SalesTags.Projects)
            .WithSummary("فك المحتجزات (accounting.create، If-Match): إجراء مالي مرة وحدة بعد التسليم")
            .WithDescription("409 Project.NotHandedOver / RetentionAlreadyReleased، وقبل تاريخ الاستحقاق 409 Project.RetentionNotDue (مع dueOn) إلا مع early=true، وتاريخ في المستقبل 400 Project.ReleaseInFuture. بيثبّت retention.releasedOn وreleasedAmount (المحتجز ساعتها) ونشاط project.");
}
