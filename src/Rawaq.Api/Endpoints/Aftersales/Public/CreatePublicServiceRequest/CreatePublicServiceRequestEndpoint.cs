using Mediator;
using Rawaq.Api.Endpoints.Aftersales.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Aftersales.Public.Commands.CreatePublicServiceRequest;

namespace Rawaq.Api.Endpoints.Aftersales.Public.CreatePublicServiceRequest;

internal sealed class CreatePublicServiceRequestEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("public/doors/{token}/service-requests", async (string token, PublicServiceRequest r, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new CreatePublicServiceRequestCommand(token, r.Name, r.Phone, r.Description), ct);
                if (result.IsFailure)
                {
                    return result.Error.ToProblem();
                }

                // 201 for a new ticket, 200 when the request was added to the door's live ticket (R8); no Location: the visitor cannot read the ticket back.
                return Results.Json(result.Value, statusCode: result.Value.Existing ? StatusCodes.Status200OK : StatusCodes.Status201Created);
            })
            .AddEndpointFilter<BodySizeLimitFilter>()
            .AddEndpointFilter<HoneypotFilter>()
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(BodySizeLimitFilter.MaxBytes))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicWrite)
            .WithTags(AftersalesTags.PublicDoors)
            .WithSummary("طلب صيانة من صفحة الباب العامة (مجهول، public-write، 32KB): name وphone وdescription وwebsite (فخ بوتات)")
            .WithDescription("201 { ticketNo, existing:false }، أو 200 { ticketNo, existing:true } إذا للباب طلب قائم (يُضاف الوصف الجديد إليه)، و204 للفخ. 400 ServiceTicket.Invalid مع failedRules، 409 DoorUnit.OrderCancelled، 409 DoorUnit.Inactive (باب موقوف)، 404 DoorUnit.NotFound.");
}
