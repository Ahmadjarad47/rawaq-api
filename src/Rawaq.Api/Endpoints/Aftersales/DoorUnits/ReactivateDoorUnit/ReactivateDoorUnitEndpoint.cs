using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.DoorUnits.Commands.ReactivateDoorUnit;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.DoorUnits.ReactivateDoorUnit;

internal sealed class ReactivateDoorUnitEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("door-units/{id:guid}/reactivate", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new ReactivateDoorUnitCommand(id, version), ct)).ToETagResult(http.Response, u => u.Version))
            .RequireAuthorization(Permissions.AftersalesEdit)
            .WithTags(AftersalesTags.DoorUnits)
            .WithSummary("إعادة تفعيل باب موقوف (aftersales.edit، If-Match)")
            .WithDescription("200 تفاصيل الباب + ETag؛ السبب يُمسح. 409 DoorUnit.AlreadyActive. سطر تدقيق reactivate.");
}
