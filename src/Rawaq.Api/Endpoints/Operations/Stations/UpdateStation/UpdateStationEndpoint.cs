using Mediator;
using Rawaq.Api.Endpoints.Operations.Stations.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Stations.Commands.UpdateStation;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Stations.UpdateStation;

internal sealed class UpdateStationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("stations/{id:guid}", async (Guid id, StationRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateStationCommand(id, r.Name, r.NameEn, r.Kind, r.DoorsPerDay, r.Active, r.SortOrder, version), ct)).ToETagResult(http.Response, s => s.Version))
            .RequireAuthorization(Permissions.ProductionEdit)
            .WithTags(OperationsTags.Stations)
            .WithSummary("تعديل محطة (production.edit، If-Match): الاسم والنوع والطاقة والتفعيل (والترتيب إن أُرسل)")
            .WithDescription("طاقة الخط = أصغر طاقة بين المحطات الفعّالة، فتعطيل محطة أو تغيير طاقتها يبدّل تقديرات الحمل والطابور. 400 Station.InvalidCapacity.");
}
