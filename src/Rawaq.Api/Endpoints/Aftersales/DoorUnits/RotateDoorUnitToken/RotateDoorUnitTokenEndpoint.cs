using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.DoorUnits.Commands.RotateDoorUnitToken;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.DoorUnits.RotateDoorUnitToken;

internal sealed class RotateDoorUnitTokenEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("door-units/{id:guid}/rotate-token", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new RotateDoorUnitTokenCommand(id, version), ct)).ToETagResult(http.Response, r => r.Version))
            .RequireAuthorization(Permissions.AftersalesEdit)
            .WithTags(AftersalesTags.DoorUnits)
            .WithSummary("تبديل رمز QR للباب (aftersales.edit، If-Match): الرمز القديم يتوقف فوراً")
            .WithDescription("200 { publicUrl, version } + ETag. للستيكر الضايع أو المُساء استعماله؛ سطر تدقيق rotate-token بدون الرمز نفسه.");
}
