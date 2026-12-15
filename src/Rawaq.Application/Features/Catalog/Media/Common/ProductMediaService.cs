using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Files;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Catalog.Media.Commands.UploadProductMedia;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Catalog.Media.Common;

/// <summary>
/// The one place a file becomes a product photo or model (spec 28 R1 to R7, R9, R10). The order is: the product (R1), the live count (R4), the size (R3), the type from the first bytes (R2),
/// the processing or the GLB check (R5, R9), the colour (R6) and the cover (R7); then the files, and last the row in one save (with the old cover cleared or the old model soft-deleted).
/// When the row cannot be saved the written files are removed again. The product row is only read, never changed (section 2.1). Permissions are the endpoint's job.
/// </summary>
internal sealed class ProductMediaService(IApplicationDbContext db, IUnitOfWork unitOfWork, IFileStore store, IImageProcessor images, IClock clock, IUserContext user)
{
    private const string TextureType = "texture-type";
    private const string TextureTooLarge = "texture-too-large";

    /// <summary>The upload; <see cref="UploadProductMediaCommand.Kind"/> and <see cref="UploadProductMediaCommand.Content"/> were checked by the handler.</summary>
    public async Task<Result<MediaResponse>> UploadAsync(UploadProductMediaCommand c, CancellationToken cancellationToken)
    {
        var kind = c.Kind!.Value;
        var product = await db.Products.AsNoTracking().Include(p => p.Colors).FirstOrDefaultAsync(p => p.Id == c.ProductId, cancellationToken);
        if (product is null)
        {
            return ProductErrors.NotFound;
        }

        // Tracked: the old cover or the old model changes in the same save.
        var live = await db.ProductMedia.Where(m => m.ProductId == c.ProductId && m.DeletedAt == null).ToListAsync(cancellationToken);
        var limit = ProductMediaLimits.MaxCountFor(kind);
        if (kind == MediaKind.Photo && live.Count(m => m.Kind == MediaKind.Photo) >= limit)
        {
            return ProductMediaErrors.LimitReached(limit);
        }

        var maxBytes = ProductMediaLimits.MaxBytesFor(kind);
        if (c.Length > maxBytes)
        {
            return ProductMediaErrors.TooLarge(maxBytes);
        }

        var bytes = await UploadReader.ReadAsync(c.Content!, maxBytes, cancellationToken);
        if (bytes is null)
        {
            return ProductMediaErrors.TooLarge(maxBytes);
        }

        if (bytes.Length == 0)
        {
            return ProductMediaErrors.Empty;
        }

        var accepted = MediaSniffer.AcceptedFor(kind);
        var type = MediaSniffer.Detect(bytes);
        if (type is null || !accepted.Contains(type))
        {
            return ProductMediaErrors.TypeNotAllowed(accepted);
        }

        var prepared = kind == MediaKind.Photo ? PreparePhoto(bytes) : PrepareModel(bytes, c.TintMaterial);
        if (prepared.IsFailure)
        {
            return prepared.Error;
        }

        var colors = product.ColorCodes;
        var color = string.IsNullOrWhiteSpace(c.Color) ? null : c.Color.Trim();
        if (kind == MediaKind.Photo && color is not null && !colors.Contains(color, StringComparer.Ordinal))
        {
            return ProductMediaErrors.ColorNotOnProduct;
        }

        var cover = live.SingleOrDefault(m => m.IsCover);
        var isCover = c.IsCover == true || (kind == MediaKind.Photo && cover is null);
        var sortOrder = (short)Math.Min(live.Count == 0 ? 0 : live.Max(m => m.SortOrder) + 1, ProductMediaLimits.MaxSortOrder);
        var name = UploadedFileName.Clean(c.FileName, MediaSniffer.ExtensionOf(type), kind.ToString().ToLowerInvariant(), ProductMediaLimits.OriginalNameMax);
        var p = prepared.Value;
        var created = ProductMedia.Create(new ProductMediaDraft(
            Guid.CreateVersion7(), c.ProductId, kind, color, isCover, sortOrder, c.AltAr, c.AltEn, c.TintMaterial, p.Hash, name, p.Size, p.Width, p.Height, p.Triangles, p.TextureCount));
        if (created.IsFailure)
        {
            return created.Error;
        }

        var media = created.Value;
        var now = clock.UtcNow;
        if (isCover)
        {
            cover?.SetCover(false, now, user.UserId);
        }

        if (kind == MediaKind.Model)
        {
            // R4: one live model; the new one replaces the old one in the same save.
            live.SingleOrDefault(m => m.Kind == MediaKind.Model)?.Delete(now, user.UserId);
        }

        // R10: the files first, then the row; a row that cannot be saved takes its files with it.
        var keys = new List<string>();
        try
        {
            foreach (var file in p.Files)
            {
                var key = ProductMediaKeys.For(c.ProductId, media.Id, file.Variant);
                keys.Add(key);
                await store.SaveAsync(key, file.Content, MediaVariants.ContentType(file.Variant), cancellationToken);
            }

            db.ProductMedia.Add(media);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception failure)
        {
            foreach (var key in keys)
            {
                await store.DeleteAsync(key, CancellationToken.None);
            }

            // R1 again: the product was deleted between the first check and the save (its foreign key refused the row).
            if (failure is DbUpdateException && !await db.Products.AnyAsync(x => x.Id == c.ProductId, CancellationToken.None))
            {
                return ProductErrors.NotFound;
            }

            throw;
        }

        var uploadedBy = await db.Users.AsNoTracking().Where(u => u.Id == media.CreatedBy).Select(u => u.Name).FirstOrDefaultAsync(cancellationToken);
        return media.ToResponse(colors, uploadedBy);
    }

    /// <summary>R5: decoded, turned upright, re-encoded as the four variants; the longest side must be at least 800 (images under 1600 are not scaled, so this is the uploaded size).</summary>
    private Result<Prepared> PreparePhoto(byte[] bytes)
    {
        if (images.ProcessCatalogPhoto(bytes) is not { } photo)
        {
            return ProductMediaErrors.Unreadable;
        }

        if (Math.Max(photo.Width, photo.Height) < ProductMediaLimits.MinPhotoSide)
        {
            return ProductMediaErrors.TooSmall(ProductMediaLimits.MinPhotoSide);
        }

        var main = photo.Variants.Single(v => v.Variant == MediaVariant.W1600).Content;
        return new Prepared(photo.Variants, Hash(main), photo.Variants.Sum(v => (long)v.Content.Length), photo.Width, photo.Height, null, null);
    }

    /// <summary>
    /// R9: the structure and limits of the GLB, then every embedded texture: its first bytes must be the declared type and its header must read (else <c>texture-type</c>), and no side
    /// above 4096 (<c>texture-too-large</c>). The bytes are kept as uploaded.
    /// </summary>
    private Result<Prepared> PrepareModel(byte[] bytes, string? tintMaterial)
    {
        var inspected = GlbInspector.Inspect(bytes, string.IsNullOrWhiteSpace(tintMaterial) ? null : tintMaterial);
        if (inspected.IsFailure)
        {
            return inspected.Error;
        }

        var info = inspected.Value;
        foreach (var image in info.Images)
        {
            // The declared mimeType is only what the file says: the bytes must be that type too (a GIF or BMP declared image/png decodes in Skia but is no allowed texture).
            var texture = bytes.AsSpan(image.Offset, image.Length);
            if (FileSniffer.Detect(texture) != image.MimeType || images.Probe(texture) is not { } size)
            {
                return ProductMediaErrors.ModelInvalid(TextureType);
            }

            if (Math.Max(size.Width, size.Height) > ProductMediaLimits.MaxTextureSide)
            {
                return ProductMediaErrors.ModelInvalid(TextureTooLarge);
            }
        }

        return new Prepared([new CatalogVariant(MediaVariant.Model, bytes)], Hash(bytes), bytes.Length, null, null, info.Triangles, info.Images.Count);
    }

    private static string Hash(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    /// <summary>What is stored for one upload: the files, the hash of the main one, their total size, and the photo's size or the model's counts.</summary>
    private sealed record Prepared(IReadOnlyList<CatalogVariant> Files, string Hash, long Size, int? Width, int? Height, int? Triangles, int? TextureCount);
}
