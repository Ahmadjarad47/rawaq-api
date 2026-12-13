using Mediator;
using Microsoft.AspNetCore.Mvc;
using Rawaq.Api.Endpoints.Files.Common;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Files.Attachments.Commands.CaptureSignature;
using Rawaq.Domain.Files;

namespace Rawaq.Api.Endpoints.Files.Attachments.CaptureSignature;

internal sealed class CaptureSignatureEndpoint : IEndpoint
{
    /// <summary>A 1 MB PNG in base64 plus the other fields.</summary>
    public const long MaxRequestBytes = 2 * 1024 * 1024;

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("files/signatures", async (CaptureSignatureRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
            {
                var type = KebabCaseEnum.ParseQuery<AttachmentOwnerType>(r.OwnerType, "ownerType", out var problem);
                return problem ?? (await sender.Send(new CaptureSignatureCommand(type, r.OwnerId, r.SignerName, r.SignerRole, r.Image), ct))
                    .ToCreatedETagResult(response, a => a.Version, a => "/api/v1/files/" + a.Id);
            })
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .WithTags(FilesTags.Attachments)
            .WithSummary("توقيع من لوحة الرسم (صلاحية التعديل لصاحب السجل): ownerType = job|service-ticket|order|survey، signerName، signerRole = customer|technician|storekeeper، image (data:image/png;base64,…)")
            .WithDescription("201 + Location + ETag، والوقت من السيرفر. 400 Attachment.Invalid (failedRules: ownerType, signerName, signerRole, image)، 400 Attachment.SignatureEmpty (لوحة فاضية)، "
                + "400 Attachment.TypeNotAllowed (غير PNG)، 403 Attachment.Forbidden، 404 Attachment.OwnerNotFound، 409 Attachment.LimitReached (5 توقيعات).");
}
