using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Files.Attachments.Queries.GetAttachments;
using Rawaq.Domain.Files;

namespace Rawaq.Api.Endpoints.Files.Attachments.GetAttachments;

internal sealed class GetAttachmentsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("files", async (string? ownerType, Guid? ownerId, string? kind, ISender sender, CancellationToken ct) =>
            {
                var type = KebabCaseEnum.ParseQuery<AttachmentOwnerType>(ownerType, "ownerType", out var problem);
                if (problem is not null)
                {
                    return problem;
                }

                var parsedKind = KebabCaseEnum.ParseQuery<AttachmentKind>(kind, "kind", out problem);
                return problem ?? (await sender.Send(new GetAttachmentsQuery(type, ownerId ?? Guid.Empty, parsedKind), ct)).ToHttpResult();
            })
            .WithTags(FilesTags.Attachments)
            .WithSummary("مرفقات سجل (صلاحية القراءة لصاحب السجل): ownerType = order|job|service-ticket|door-unit|survey|survey-opening|review|customer|quote|contract-project، ownerId، kind?")
            .WithDescription("{ items } الأقدم أولاً، كل عنصر: id, ownerType, ownerId, kind, source, originalName, contentType, size, width, height, caption, hasThumbnail, signer?{name,role,signedAt}, createdAt, uploadedBy, uploadedByName, version. "
                + "للقياس (survey) تنضاف صور فتحاته. 403 Attachment.Forbidden، 404 Attachment.OwnerNotFound، 400 Attachment.Invalid أو Request.InvalidEnum.");
}
