using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>
/// The one place a file becomes an attachment (spec 15 R3 to R9) and the <see cref="IAttachments"/> contract of other parts. The order is: the cheap checks (owner, count, size), the type from the first
/// bytes, the image processing, the store (file then thumbnail), and last the row; when the row cannot be saved the written files are removed again. Permissions are the caller's job.
/// </summary>
internal sealed class AttachmentService(IApplicationDbContext db, IUnitOfWork unitOfWork, IFileStore store, IImageProcessor images, IClock clock) : IAttachments
{
    public async Task<IReadOnlyList<AttachmentInfo>> ListAsync(AttachmentOwner owner, CancellationToken cancellationToken) =>
        await Live(owner).OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .Select(a => new AttachmentInfo(
                a.Id, a.OwnerType, a.OwnerId, a.Kind, a.Source, a.OriginalName, a.ContentType, a.Size,
                a.SignerName != null ? new Signer(a.SignerName, a.SignerRole!.Value, a.SignedAt!.Value) : null, a.CreatedAt, a.Version))
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(AttachmentOwner owner, AttachmentKind? kind, CancellationToken cancellationToken) =>
        kind is { } k ? Live(owner).CountAsync(a => a.Kind == k, cancellationToken) : Live(owner).CountAsync(cancellationToken);

    public Task<bool> HasSignatureAsync(AttachmentOwner owner, SignerRole role, CancellationToken cancellationToken) =>
        Live(owner).AnyAsync(a => a.Kind == AttachmentKind.Signature && a.SignerRole == role, cancellationToken);

    public async Task<Result<AttachmentInfo>> AttachAsync(AttachmentUpload upload, CancellationToken cancellationToken)
    {
        if (Attachment.Validate(upload.Kind, upload.Caption, upload.Signer) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        if (!await OwnerLookup.ExistsAsync(db, upload.Owner, cancellationToken))
        {
            return AttachmentErrors.OwnerNotFound;
        }

        var limit = AttachmentLimits.MaxCountFor(upload.Kind);
        if (await CountAsync(upload.Owner, upload.Kind, cancellationToken) >= limit)
        {
            return AttachmentErrors.LimitReached(limit);
        }

        var maxBytes = AttachmentLimits.MaxBytesFor(upload.Kind, upload.Source);
        if (upload.Length > maxBytes)
        {
            return AttachmentErrors.TooLarge(maxBytes);
        }

        var bytes = await ReadAsync(upload.Content, maxBytes, cancellationToken);
        if (bytes is null)
        {
            return AttachmentErrors.TooLarge(maxBytes);
        }

        if (bytes.Length == 0)
        {
            return AttachmentErrors.Empty;
        }

        var accepted = AttachmentLimits.AcceptedFor(upload.Kind);
        var detected = FileSniffer.Detect(bytes);
        if (detected is null || !accepted.Contains(detected))
        {
            return AttachmentErrors.TypeNotAllowed(accepted);
        }

        var prepared = Prepare(bytes, detected, upload.Kind);
        if (prepared.IsFailure)
        {
            return prepared.Error;
        }

        var (content, contentType, width, height, thumbnail) = prepared.Value;
        var id = Guid.CreateVersion7();
        var key = AttachmentKeys.For(upload.Owner.Type, id, clock.UtcNow, AttachmentKeys.ExtensionOf(contentType));
        var thumbnailKey = thumbnail is null ? null : AttachmentKeys.ThumbnailOf(key);
        var file = new StoredFile(key, contentType, content.Length, Convert.ToHexStringLower(SHA256.HashData(content)), thumbnailKey, width, height);
        var created = Attachment.Create(new AttachmentDraft(id, upload.Owner.Type, upload.Owner.Id, upload.Kind, upload.Source, upload.FileName, upload.Caption, file, upload.Signer));
        if (created.IsFailure)
        {
            return created.Error;
        }

        // R9: the file first, then the row; a row that cannot be saved takes its files with it.
        await store.SaveAsync(key, content, contentType, cancellationToken);
        try
        {
            if (thumbnail is not null)
            {
                await store.SaveAsync(thumbnailKey!, thumbnail, AttachmentLimits.Jpeg, cancellationToken);
            }

            db.Attachments.Add(created.Value);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await store.DeleteAsync(key, CancellationToken.None);
            if (thumbnailKey is not null)
            {
                await store.DeleteAsync(thumbnailKey, CancellationToken.None);
            }

            throw;
        }

        var a = created.Value;
        return new AttachmentInfo(a.Id, a.OwnerType, a.OwnerId, a.Kind, a.Source, a.OriginalName, a.ContentType, a.Size, a.Signer, a.CreatedAt, a.Version);
    }

    private IQueryable<Attachment> Live(AttachmentOwner owner) =>
        db.Attachments.AsNoTracking().Where(a => a.OwnerType == owner.Type && a.OwnerId == owner.Id && a.DeletedAt == null);

    /// <summary>R7 and R12: a PDF as it is; an image decoded, turned upright, scaled and re-encoded (so its EXIF is gone) with a thumbnail; a signature checked for its size and its ink.</summary>
    private Result<(byte[] Content, string ContentType, int? Width, int? Height, byte[]? Thumbnail)> Prepare(byte[] bytes, string detected, AttachmentKind kind)
    {
        if (detected == AttachmentLimits.Pdf)
        {
            return (bytes, AttachmentLimits.Pdf, null, null, null);
        }

        var signature = kind == AttachmentKind.Signature;
        if (images.Process(bytes, signature ? ImageProfile.Signature : ImageProfile.Photo) is not { } image)
        {
            return AttachmentErrors.Unreadable;
        }

        if (signature)
        {
            if (image.Width > AttachmentLimits.MaxSignatureWidth || image.Height > AttachmentLimits.MaxSignatureHeight)
            {
                return AttachmentErrors.Invalid(["image"]);
            }

            if (image.Ink < AttachmentLimits.MinSignatureInk)
            {
                return AttachmentErrors.SignatureEmpty;
            }
        }

        return (image.Content, image.ContentType, image.Width, image.Height, image.Thumbnail);
    }

    /// <summary>The whole content, or null when it is longer than <paramref name="max"/> (read at most one byte past it).</summary>
    private static async Task<byte[]?> ReadAsync(Stream content, long max, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long total = 0;
        int read;
        while ((read = await content.ReadAsync(chunk, ct)) > 0)
        {
            total += read;
            if (total > max)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
