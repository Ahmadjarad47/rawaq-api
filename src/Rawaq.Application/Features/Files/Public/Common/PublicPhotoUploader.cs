using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Public.Common;

/// <summary>
/// R15 and R16: the shared part of a customer's photo from a public page: the limit of the settings (0 is off), the count of the public photos already on the record, then the usual attach as a public photo.
/// The count and the insert run in one transaction under a lock on the record, so parallel uploads are counted one after the other and never pass the limit together.
/// </summary>
internal sealed class PublicPhotoUploader(IApplicationDbContext db, IAttachments attachments, IUnitOfWork unitOfWork, IDbLocks locks)
{
    public async Task<Result<PublicPhotoResponse>> UploadAsync(AttachmentOwner owner, string? fileName, Stream content, long? length, CancellationToken ct)
    {
        int limit = await db.AppSettings.AsNoTracking().Select(s => s.PublicPhotoLimit).FirstAsync(ct);
        if (limit == 0)
        {
            return AttachmentErrors.PublicUploadsOff;
        }

        return await unitOfWork.InTransactionAsync<Result<PublicPhotoResponse>>(
            async token =>
            {
                await locks.AcquireAsync($"attach:{owner.Type}:{owner.Id}", token);
                var count = await db.Attachments.CountAsync(
                    a => a.OwnerType == owner.Type && a.OwnerId == owner.Id && a.Source == AttachmentSource.Public && a.DeletedAt == null, token);
                if (count >= limit)
                {
                    return AttachmentErrors.LimitReached(limit);
                }

                var attached = await attachments.AttachAsync(new AttachmentUpload(owner, AttachmentKind.Photo, AttachmentSource.Public, fileName, null, content, length), token);
                return attached.IsFailure ? attached.Error : new PublicPhotoResponse(count + 1, limit);
            },
            ct);
    }
}
