using Mediator;
using Microsoft.AspNetCore.Mvc;
using Rawaq.Api.Endpoints.Files.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Files.Public.Commands.UploadDoorPhoto;
using Rawaq.Domain.Files;

namespace Rawaq.Api.Endpoints.Files.Public.UploadDoorPhoto;

internal sealed class UploadDoorPhotoEndpoint : IEndpoint
{
    /// <summary>A 10 MB photo plus room for the form.</summary>
    public const long MaxRequestBytes = AttachmentLimits.MaxPublicPhotoBytes + (256 * 1024);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("public/doors/{token}/photos", async (string token, [FromForm] PublicPhotoForm form, ISender sender, CancellationToken ct) =>
            {
                await using var content = form.File?.OpenReadStream() ?? Stream.Null;
                var result = await sender.Send(new UploadDoorPhotoCommand(token, form.File?.FileName, content, form.File?.Length ?? 0), ct);
                return result.IsFailure ? result.Error.ToProblem() : Results.Json(result.Value, statusCode: StatusCodes.Status201Created);
            })
            .AddEndpointFilter<HoneypotFilter>()
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.PublicWrite)
            .WithTags(FilesTags.Public)
            .WithSummary("صورة من الزبون مع طلب الصيانة (مجهول، public-write، multipart حتى 10MB): file، website (فخ بوتات)")
            .WithDescription("201 { count, limit } (بدون معرّفات)، و204 للفخ. الصورة تنضاف للطلب القائم للباب. 404 DoorUnit.NotFound، 409 Attachment.NoOpenRequest/LimitReached/PublicUploadsOff، "
                + "400 Attachment.TypeNotAllowed/TooLarge/Empty/Unreadable.");
}
