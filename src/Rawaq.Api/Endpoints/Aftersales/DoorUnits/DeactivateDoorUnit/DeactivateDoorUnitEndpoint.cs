using Mediator;
using Rawaq.Api.Endpoints.Aftersales.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.DoorUnits.Commands.DeactivateDoorUnit;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.DoorUnits.DeactivateDoorUnit;

internal sealed class DeactivateDoorUnitEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("door-units/{id:guid}/deactivate", async (Guid id, DeactivateDoorUnitRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeactivateDoorUnitCommand(id, r.Reason, version), ct)).ToETagResult(http.Response, u => u.Version))
            .RequireAuthorization(Permissions.AftersalesEdit)
            .WithTags(AftersalesTags.DoorUnits)
            .WithSummary("إيقاف باب (aftersales.edit، If-Match): أُزيل أو استُبدل، مع السبب")
            .WithDescription("200 تفاصيل الباب + ETag. الصفحة العامة تقول إن الباب لم يعد فعّالاً وترفض طلبات الصيانة، والتذكير والستيكرات تتخطاه. "
                + "400 DoorUnit.ReasonRequired (السبب 3..200)، 409 DoorUnit.HasLiveTicket (طلب صيانة قائم)، 409 DoorUnit.AlreadyInactive. سطر تدقيق deactivate.");
}
