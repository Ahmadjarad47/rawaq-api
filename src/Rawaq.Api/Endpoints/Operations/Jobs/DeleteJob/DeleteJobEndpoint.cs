using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Jobs.Commands.DeleteJob;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Jobs.DeleteJob;

internal sealed class DeleteJobEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("jobs/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteJobCommand(id, version), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.DeliveryDelete)
            .WithTags(OperationsTags.Jobs)
            .WithSummary("حذف مهمة (delivery.delete، If-Match): planned أو failed فقط")
            .WithDescription("409 Job.NotDeletable.");
}
