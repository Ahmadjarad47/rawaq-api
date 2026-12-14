using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Operations.Tech.Queries.GetTechJob;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Operations.Tech.GetTechJob;

internal sealed class GetTechJobEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("tech/jobs/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetTechJobQuery(id), ct)).ToETagResult(response, j => j.Version))
            .RequireAuthorization(Permissions.DeliveryView)
            .WithTags(OperationsTags.Tech)
            .WithSummary("الفني: مهمة من مهام فرقي (delivery.view) + ETag")
            .WithDescription("العميل (الهاتف ورابط واتساب)، العنوان ورابط الخريطة، الفريق، الأبواب (الموديل واللون بالعربي والإنجليزي، المقاس، الكمية، أكواد الوحدات)، عدد الصور، signatureRequired وsignature، allowedStatuses، fieldNotes. بدون أسعار. مهمة فريق تاني ← 404 Job.NotFound.");
}
