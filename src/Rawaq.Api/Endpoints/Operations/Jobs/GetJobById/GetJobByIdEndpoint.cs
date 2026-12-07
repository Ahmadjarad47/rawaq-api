using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Jobs.Queries.GetJobById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Jobs.GetJobById;

internal sealed class GetJobByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("jobs/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetJobByIdQuery(id), ct)).ToETagResult(response, j => j.Version))
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Jobs)
            .WithSummary("مهمة واحدة (delivery.view، ETag)")
            .WithDescription("نفس صف القائمة. 404 Job.NotFound.");
}
