using System.Text.RegularExpressions;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.Catalog.Media;

/// <summary>
/// A photo or the 3D model of a door model (<c>catalog.product_media</c>, spec 28). The files live in the store under <see cref="ProductMediaKeys.Prefix"/>; this row is what the API lists
/// and serves them by. It has its own version: a change here never touches the product's version (section 2.1). A delete is soft; the daily sweep removes the row and its files (R16).
/// </summary>
public sealed partial class ProductMedia : AuditableEntity
{
    private ProductMedia(Guid id)
        : base(id)
    {
    }

    private ProductMedia()
    {
    }

    public Guid ProductId { get; private set; }

    public MediaKind Kind { get; private set; }

    /// <summary>A <c>door-color</c> lookup code; photos only.</summary>
    public string? Color { get; private set; }

    /// <summary>At most one live cover per product (R7); photos only.</summary>
    public bool IsCover { get; private set; }

    public short SortOrder { get; private set; }

    /// <summary>Empty means the product's name.</summary>
    public string? AltAr { get; private set; }

    /// <summary>Empty means the product's English name.</summary>
    public string? AltEn { get; private set; }

    /// <summary>The material of the model that takes the chosen colour; models only. Kept exactly as given (it must match a material name in the file, R9).</summary>
    public string? TintMaterial { get; private set; }

    /// <summary>The SHA-256 of the main stored file (64 lower-case hex characters): the 1600 variant of a photo, the GLB of a model.</summary>
    public string Hash { get; private set; } = string.Empty;

    public string OriginalName { get; private set; } = string.Empty;

    /// <summary>The total size of the stored files of this row in bytes.</summary>
    public long Size { get; private set; }

    /// <summary>The size of the main photo; null for a model.</summary>
    public int? Width { get; private set; }

    public int? Height { get; private set; }

    /// <summary>From the GLB check (R9); null for a photo.</summary>
    public int? Triangles { get; private set; }

    public int? TextureCount { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public Guid? DeletedBy { get; private set; }

    public bool IsLive => DeletedAt == null;

    /// <summary>The first 8 characters of <see cref="Hash"/>: the part of the public URL that changes with the content (R12).</summary>
    public string Hash8 => Hash[..8];

    /// <summary>Section 2.1 and R6: the shape of the row. Returns <c>Media.Invalid</c> with every rule that failed.</summary>
    public static Result Validate(ProductMediaDraft d)
    {
        var failed = CheckEditable(d.Kind, d.Color, d.AltAr, d.AltEn, d.TintMaterial);
        var photo = d.Kind == MediaKind.Photo;

        if (d.IsCover && !photo)
        {
            failed.Add("isCover");
        }

        if (d.SortOrder is < 0 or > ProductMediaLimits.MaxSortOrder)
        {
            failed.Add("sortOrder");
        }

        if (d.Hash is null || !HashPattern().IsMatch(d.Hash))
        {
            failed.Add("hash");
        }

        if (d.OriginalName?.Trim().Length is not (> 0 and <= ProductMediaLimits.OriginalNameMax))
        {
            failed.Add("originalName");
        }

        if (d.Size <= 0)
        {
            failed.Add("size");
        }

        if (photo ? d.Width is not > 0 : d.Width is not null)
        {
            failed.Add("width");
        }

        if (photo ? d.Height is not > 0 : d.Height is not null)
        {
            failed.Add("height");
        }

        if (photo ? d.Triangles is not null : d.Triangles is not >= 0)
        {
            failed.Add("triangles");
        }

        if (photo ? d.TextureCount is not null : d.TextureCount is not >= 0)
        {
            failed.Add("textureCount");
        }

        return failed.Count == 0 ? Result.Success() : ProductMediaErrors.Invalid(failed);
    }

    /// <summary>A new live row for files already in the store (R10).</summary>
    public static Result<ProductMedia> Create(ProductMediaDraft d)
    {
        if (Validate(d) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var media = new ProductMedia(d.Id)
        {
            ProductId = d.ProductId,
            Kind = d.Kind,
            IsCover = d.IsCover,
            SortOrder = d.SortOrder,
            Hash = d.Hash,
            OriginalName = d.OriginalName.Trim(),
            Size = d.Size,
            Width = d.Width,
            Height = d.Height,
            Triangles = d.Triangles,
            TextureCount = d.TextureCount,
        };
        media.Assign(d.Color, d.AltAr, d.AltEn, d.TintMaterial);
        return media;
    }

    /// <summary>
    /// The editable fields, all given (the handler merges what the client left out). The handler checks first that the colour is on the product (R6). Blank text clears a field.
    /// A deleted row cannot be edited (it never regains a colour).
    /// </summary>
    public Result Edit(string? color, string? altAr, string? altEn, string? tintMaterial, DateTimeOffset at, Guid? by)
    {
        EnsureLive();
        var failed = CheckEditable(Kind, color, altAr, altEn, tintMaterial);
        if (failed.Count > 0)
        {
            return ProductMediaErrors.Invalid(failed);
        }

        if (Assign(color, altAr, altEn, tintMaterial))
        {
            SetUpdated(at, by);
        }

        return Result.Success();
    }

    /// <summary>R7. Only a live photo can be the cover; the handler clears the old cover in the same transaction.</summary>
    public void SetCover(bool on, DateTimeOffset at, Guid? by)
    {
        EnsureLive();
        if (on && Kind != MediaKind.Photo)
        {
            throw new InvalidOperationException("Only a photo can be the cover.");
        }

        if (IsCover != on)
        {
            IsCover = on;
            SetUpdated(at, by);
        }
    }

    /// <summary>R8: the new place of this live row (0..99).</summary>
    public void MoveTo(short sortOrder, DateTimeOffset at, Guid? by)
    {
        EnsureLive();
        ArgumentOutOfRangeException.ThrowIfNegative(sortOrder);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sortOrder, ProductMediaLimits.MaxSortOrder);

        if (SortOrder != sortOrder)
        {
            SortOrder = sortOrder;
            SetUpdated(at, by);
        }
    }

    /// <summary>
    /// R11: a soft delete that also gives up the cover (the handler promotes the next photo, R7) and the colour: a deleted row is never shown or restored, so only live rows hold
    /// the colour's RESTRICT key and the live-photo usage count (R15) is exact. Deleting twice is a no-op.
    /// </summary>
    public void Delete(DateTimeOffset at, Guid? by)
    {
        if (!IsLive)
        {
            return;
        }

        DeletedAt = at;
        DeletedBy = by;
        IsCover = false;
        Color = null;
        SetUpdated(at, by);
    }

    private static List<string> CheckEditable(MediaKind kind, string? color, string? altAr, string? altEn, string? tintMaterial)
    {
        var failed = new List<string>();
        var photo = kind == MediaKind.Photo;

        if (!Enum.IsDefined(kind))
        {
            failed.Add("kind");
        }

        if (!photo && !string.IsNullOrWhiteSpace(color))
        {
            failed.Add("color");
        }

        if ((altAr?.Trim().Length ?? 0) > ProductMediaLimits.AltMax)
        {
            failed.Add("altAr");
        }

        if ((altEn?.Trim().Length ?? 0) > ProductMediaLimits.AltMax)
        {
            failed.Add("altEn");
        }

        if (!string.IsNullOrWhiteSpace(tintMaterial) && (photo || tintMaterial.Length > ProductMediaLimits.TintMax))
        {
            failed.Add("tintMaterial");
        }

        return failed;
    }

    /// <summary>Handlers load live rows only, so a deleted row reaching a change is a bug, not a client error.</summary>
    private void EnsureLive()
    {
        if (!IsLive)
        {
            throw new InvalidOperationException("A deleted media row cannot be changed.");
        }
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Sets the editable fields; returns true when anything changed.</summary>
    private bool Assign(string? color, string? altAr, string? altEn, string? tintMaterial)
    {
        var tint = string.IsNullOrWhiteSpace(tintMaterial) ? null : tintMaterial;
        var changed = Color != Clean(color) || AltAr != Clean(altAr) || AltEn != Clean(altEn) || TintMaterial != tint;

        Color = Clean(color);
        AltAr = Clean(altAr);
        AltEn = Clean(altEn);
        TintMaterial = tint;
        return changed;
    }

    [GeneratedRegex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex HashPattern();
}
