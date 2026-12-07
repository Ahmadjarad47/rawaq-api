using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Inspections.Queries.GetInspectionById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Inspections.GetInspectionById;

internal sealed class GetInspectionByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("inspections/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetInspectionByIdQuery(id), ct)).ToETagResult(response, i => i.Version))
            .RequireAuthorization(Permissions.QualityView)
            .WithTags(OperationsTags.Inspections)
            .WithSummary("فحص واحد مع نتائجه (quality.view، ETag)")
            .WithDescription("نفس صف القائمة + results:[{itemCode, ar, en, category, pass, note}] (التسميات حتى للبنود المعطّلة) وcreatedAt. 404 Inspection.NotFound.");
}
