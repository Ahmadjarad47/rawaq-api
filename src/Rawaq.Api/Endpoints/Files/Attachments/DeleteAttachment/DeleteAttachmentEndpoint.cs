using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Files.Attachments.Commands.DeleteAttachment;

namespace Rawaq.Api.Endpoints.Files.Attachments.DeleteAttachment;

internal sealed class DeleteAttachmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete("files/{id:guid}", async (Guid id, HttpRequest request, ISender sender, CancellationToken ct) =>
                request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new DeleteAttachmentCommand(id, version), ct)).ToHttpResult())
            .WithTags(FilesTags.Attachments)
            .WithSummary("حذف مرفق (حذف ناعم، If-Match): صلاحية التعديل لصاحبه، وللتوقيع صلاحية الحذف")
            .WithDescription("204. 404 Attachment.NotFound، 403 Attachment.Forbidden، 428/412. الملف يُمسح نهائياً بعد 30 يوماً بالمهمة اليومية files-cleanup.");
}
