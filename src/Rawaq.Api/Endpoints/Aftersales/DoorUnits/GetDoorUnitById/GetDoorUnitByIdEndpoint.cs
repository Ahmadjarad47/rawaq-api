using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.DoorUnits.Queries.GetDoorUnitById;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.DoorUnits.GetDoorUnitById;

internal sealed class GetDoorUnitByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("door-units/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetDoorUnitByIdQuery(id), ct)).ToETagResult(response, u => u.Version))
            .RequireAuthorization(Permissions.AftersalesView)
            .WithTags(AftersalesTags.DoorUnits)
            .WithSummary("باب واحد (aftersales.view، ETag) مع رابط صفحته العامة (publicUrl) وآخر طلبات الصيانة عليه")
            .WithDescription("404 DoorUnit.NotFound.");
}
