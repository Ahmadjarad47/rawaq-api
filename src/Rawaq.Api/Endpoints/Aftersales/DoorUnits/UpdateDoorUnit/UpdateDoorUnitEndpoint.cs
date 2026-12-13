using Mediator;
using Rawaq.Api.Endpoints.Aftersales.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.DoorUnits.Commands.UpdateDoorUnit;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Aftersales.DoorUnits.UpdateDoorUnit;

internal sealed class UpdateDoorUnitEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("door-units/{id:guid}", async (Guid id, UpdateDoorUnitRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateDoorUnitCommand(id, r.InstalledOn, r.WarrantyMonths, r.NextMaintenanceOn, version), ct)).ToETagResult(http.Response, u => u.Version))
            .RequireAuthorization(Permissions.AftersalesEdit)
            .WithTags(AftersalesTags.DoorUnits)
            .WithSummary("تصحيح باب (aftersales.edit، If-Match): تاريخ التركيب ومدة الضمان وموعد الصيانة الجاية")
            .WithDescription("نهاية الضمان تُحسب من جديد. 400 DoorUnit.Invalid مع failedRules: installedOn (لا يتجاوز اليوم)، warrantyMonths (0..120)، nextMaintenanceOn (لا يسبق التركيب).");
}
