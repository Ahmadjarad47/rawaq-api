using System.Text;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.Files;

/// <summary>
/// A file attached to a record (<c>files.attachments</c>, spec 15): a photo, a document or a signature. The bytes live in the file store under <see cref="StorageKey"/>; this row is what the API lists,
/// checks the permission of (through the owner) and serves the file by. A delete is soft (R11): the file stays in the store until the daily clean-up removes it (R17).
/// </summary>
public sealed class Attachment : AuditableEntity
{
    public const int MaxNameLength = 200;
    public const int MaxCaptionLength = 200;
    public const int SignerNameMin = 2;
    public const int SignerNameMax = 80;

    private Attachment(Guid id)
        : base(id)
    {
    }

    private Attachment()
    {
    }

    public AttachmentOwnerType OwnerType { get; private set; }

    public Guid OwnerId { get; private set; }

    public AttachmentKind Kind { get; private set; }

    public AttachmentSource Source { get; private set; }

    public string OriginalName { get; private set; } = string.Empty;

    /// <summary>The stored type (after the processing), never what the browser claimed.</summary>
    public string ContentType { get; private set; } = string.Empty;

    /// <summary>The size of the stored file in bytes.</summary>
    public long Size { get; private set; }

    /// <summary>The SHA-256 of the stored file (64 lower-case hex characters); the ETag of the content.</summary>
    public string Sha256 { get; private set; } = string.Empty;

    public string StorageKey { get; private set; } = string.Empty;

    /// <summary>Null for a PDF.</summary>
    public string? ThumbnailKey { get; private set; }

    public int? Width { get; private set; }

    public int? Height { get; private set; }

    public string? Caption { get; private set; }

    public string? SignerName { get; private set; }

    public SignerRole? SignerRole { get; private set; }

    public DateTimeOffset? SignedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public Guid? DeletedBy { get; private set; }

    public bool IsDeleted => DeletedAt is not null;

    /// <summary>The signer of a signature, null for the other kinds.</summary>
    public Signer? Signer => SignerName is { } name && SignerRole is { } role && SignedAt is { } at ? new Signer(name, role, at) : null;

    /// <summary>
    /// R8 and R12: the caption (up to 200) and, for a signature, the signer's name (2 to 80) and a signer at all; a signature is a PNG. Returns <c>Attachment.Invalid</c> with the rules that failed.
    /// </summary>
    public static Result Validate(AttachmentKind kind, string? caption, Signer? signer)
    {
        var failed = new List<string>();
        if ((caption?.Trim().Length ?? 0) > MaxCaptionLength)
        {
            failed.Add("caption");
        }

        if (kind == AttachmentKind.Signature)
        {
            if (signer?.Name?.Trim().Length is not (>= SignerNameMin and <= SignerNameMax))
            {
                failed.Add("signerName");
            }

            if (signer is null || !Enum.IsDefined(signer.Role))
            {
                failed.Add("signerRole");
            }
        }

        return failed.Count == 0 ? Result.Success() : AttachmentErrors.Invalid(failed);
    }

    /// <summary>A new live attachment for a file already in the store (R9). The draft was checked with <see cref="Validate"/>.</summary>
    public static Result<Attachment> Create(AttachmentDraft d)
    {
        if (Validate(d.Kind, d.Caption, d.Signer) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        var extension = AttachmentKeys.ExtensionOf(d.File.ContentType);
        return new Attachment(d.Id)
        {
            OwnerType = d.OwnerType,
            OwnerId = d.OwnerId,
            Kind = d.Kind,
            Source = d.Source,
            OriginalName = CleanName(d.OriginalName, extension, d.Kind),
            Caption = string.IsNullOrWhiteSpace(d.Caption) ? null : d.Caption.Trim(),
            ContentType = d.File.ContentType,
            Size = d.File.Size,
            Sha256 = d.File.Sha256,
            StorageKey = d.File.StorageKey,
            ThumbnailKey = d.File.ThumbnailKey,
            Width = d.File.Width,
            Height = d.File.Height,
            SignerName = d.Kind == AttachmentKind.Signature ? d.Signer!.Name.Trim() : null,
            SignerRole = d.Kind == AttachmentKind.Signature ? d.Signer!.Role : null,
            SignedAt = d.Kind == AttachmentKind.Signature ? d.Signer!.SignedAt : null,
        };
    }

    /// <summary>
    /// R8: the last part of the name the browser gave (no folders), without control characters, at most 200 characters, with the extension of the stored type
    /// (a PNG saved as JPEG is renamed). An empty name becomes <c>photo</c>, <c>document</c> or <c>signature</c>.
    /// </summary>
    public static string CleanName(string? name, string extension, AttachmentKind kind)
    {
        var raw = name ?? string.Empty;
        var slash = Math.Max(raw.LastIndexOf('/'), raw.LastIndexOf('\\'));
        raw = slash >= 0 ? raw[(slash + 1)..] : raw;

        var clean = new StringBuilder(raw.Length);
        foreach (var c in raw)
        {
            if (!char.IsControl(c) && c is not ('"' or '<' or '>' or '|' or ':' or '*' or '?'))
            {
                clean.Append(c);
            }
        }

        var text = clean.ToString().Trim().Trim('.');
        var dot = text.LastIndexOf('.');
        var stem = (dot > 0 ? text[..dot] : text).Trim();
        if (stem.Length == 0)
        {
            stem = kind.ToString().ToLowerInvariant();
        }

        var suffix = "." + extension;
        if (stem.Length + suffix.Length > MaxNameLength)
        {
            stem = stem[..(MaxNameLength - suffix.Length)];
        }

        return stem + suffix;
    }

    /// <summary>R11: a soft delete. Deleting twice is a no-op.</summary>
    public void Delete(DateTimeOffset now, Guid? by)
    {
        if (IsDeleted)
        {
            return;
        }

        DeletedAt = now;
        DeletedBy = by;
    }
}
