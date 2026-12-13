using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Files.Attachments.Queries.GetAttachmentById;

namespace Rawaq.Api.Endpoints.Files.Attachments.GetAttachmentById;

internal sealed class GetAttachmentByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("files/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetAttachmentByIdQuery(id), ct)).ToETagResult(response, a => a.Version))
            .WithTags(FilesTags.Attachments)
            .WithSummary("مرفق واحد مع ETag (صلاحية القراءة لصاحبه)")
            .WithDescription("404 Attachment.NotFound (أو محذوف)، 403 Attachment.Forbidden.");
}
