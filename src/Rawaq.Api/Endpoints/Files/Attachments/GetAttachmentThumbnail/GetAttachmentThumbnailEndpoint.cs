using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Files.Attachments.Queries.GetAttachmentContent;

namespace Rawaq.Api.Endpoints.Files.Attachments.GetAttachmentThumbnail;

internal sealed class GetAttachmentThumbnailEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("files/{id:guid}/thumbnail", async (Guid id, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetAttachmentContentQuery(id, true), ct)).ToAttachmentResult(http, false))
            .WithTags(FilesTags.Attachments)
            .WithSummary("الصورة المصغّرة (JPEG حتى 320px، صلاحية القراءة لصاحب المرفق)")
            .WithDescription("نفس رؤوس الكاش. 404 Attachment.NoThumbnail للـ PDF، 404 Attachment.NotFound، 403 Attachment.Forbidden.");
}
