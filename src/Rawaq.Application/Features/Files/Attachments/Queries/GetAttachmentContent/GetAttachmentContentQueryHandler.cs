using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Attachments.Queries.GetAttachmentContent;

internal sealed class GetAttachmentContentQueryHandler(IApplicationDbContext db, IFileStore store, OwnerAccess access) : IQueryHandler<GetAttachmentContentQuery, AttachmentContent>
{
    public async ValueTask<Result<AttachmentContent>> Handle(GetAttachmentContentQuery query, CancellationToken cancellationToken)
    {
        var a = await db.Attachments.AsNoTracking()
            .Where(x => x.Id == query.Id && x.DeletedAt == null)
            .Select(x => new { x.OwnerType, x.StorageKey, x.ThumbnailKey, x.ContentType, x.Size, x.Sha256, x.OriginalName })
            .FirstOrDefaultAsync(cancellationToken);
        if (a is null)
        {
            return AttachmentErrors.NotFound;
        }

        if (!await access.AllowsAsync(a.OwnerType, OwnerAction.Read, cancellationToken))
        {
            return AttachmentErrors.Forbidden;
        }

        if (query.Thumbnail && a.ThumbnailKey is null)
        {
            return AttachmentErrors.NoThumbnail;
        }

        var key = query.Thumbnail ? a.ThumbnailKey! : a.StorageKey;
        var content = await store.OpenReadAsync(key, cancellationToken);
        if (content is null)
        {
            return AttachmentErrors.NotFound;
        }

        var length = content.KnownLength();
        var tag = a.Sha256[..32];
        return query.Thumbnail
            ? new AttachmentContent(content, AttachmentLimits.Jpeg, length, "t-" + tag, a.OriginalName[..a.OriginalName.LastIndexOf('.')] + ".thumb.jpg")
            : new AttachmentContent(content, a.ContentType, length, tag, a.OriginalName);
    }
}
