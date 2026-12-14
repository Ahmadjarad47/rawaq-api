using Mediator;
using Microsoft.AspNetCore.Mvc;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Files.Attachments.Commands.UploadAttachment;
using Rawaq.Domain.Files;

namespace Rawaq.Api.Endpoints.Files.Attachments.UploadAttachment;

internal sealed class UploadAttachmentEndpoint : IEndpoint
{
    /// <summary>The largest document (20 MB) plus room for the form.</summary>
    public const long MaxRequestBytes = AttachmentLimits.MaxDocumentBytes + (1024 * 1024);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("files", async (
                [FromForm] string? ownerType, [FromForm] Guid? ownerId, [FromForm] string? kind, [FromForm] string? caption, IFormFile? file,
                HttpResponse response, ISender sender, CancellationToken ct) =>
            {
                var type = KebabCaseEnum.ParseQuery<AttachmentOwnerType>(ownerType, "ownerType", out var problem);
                if (problem is not null)
                {
                    return problem;
                }

                var parsedKind = KebabCaseEnum.ParseQuery<AttachmentKind>(kind, "kind", out problem);
                if (problem is not null)
                {
                    return problem;
                }

                await using var content = file?.OpenReadStream();
                return (await sender.Send(new UploadAttachmentCommand(type, ownerId ?? Guid.Empty, parsedKind, caption, file?.FileName, content, file?.Length), ct))
                    .ToCreatedETagResult(response, a => a.Version, a => "/api/v1/files/" + a.Id);
            })
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .WithTags(FilesTags.Attachments)
            .WithSummary("رفع صورة أو مستند (multipart/form-data، صلاحية التعديل لصاحب السجل): ownerType، ownerId، kind = photo|document، caption?، file")
            .WithDescription("201 + Location + ETag. النوع من أول بايتات الملف: photo = JPEG/PNG/WebP (حتى 15MB)، document = PDF أو صورة (حتى 20MB). الصورة تُعاد ترميزاً بلا EXIF وبحد 2560px مع مصغّرة. "
                + "400 Attachment.Invalid/TypeNotAllowed/TooLarge/Empty/Unreadable، 403 Attachment.Forbidden، 404 Attachment.OwnerNotFound، 409 Attachment.LimitReached (40 صورة، 20 مستند).");
}
