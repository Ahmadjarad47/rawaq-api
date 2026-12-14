using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Files.Attachments.Queries.GetAttachmentContent;

namespace Rawaq.Api.Endpoints.Files.Attachments.GetAttachmentContent;

internal sealed class GetAttachmentContentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("files/{id:guid}/content", async (Guid id, bool? download, HttpContext http, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetAttachmentContentQuery(id, false), ct)).ToAttachmentResult(http, download == true))
            .WithTags(FilesTags.Attachments)
            .WithSummary("محتوى المرفق (صلاحية القراءة لصاحبه): الملف المخزّن بنوعه، inline أو attachment مع download=true")
            .WithDescription("ETag قوي من sha256 و304 مع If-None-Match، Cache-Control: private, max-age=3600، nosniff. 404 Attachment.NotFound، 403 Attachment.Forbidden.");
}
