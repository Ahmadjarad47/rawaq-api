namespace Rawaq.Domain.Files;

/// <summary>The fixed limits of spec 15 (R5, R6, R7, R12; decision 4): sizes before processing, live files per owner, the pixel limits and the stored types.</summary>
public static class AttachmentLimits
{
    public const long MaxPhotoBytes = 15L * 1024 * 1024;
    public const long MaxDocumentBytes = 20L * 1024 * 1024;
    public const long MaxSignatureBytes = 1L * 1024 * 1024;
    public const long MaxPublicPhotoBytes = 10L * 1024 * 1024;

    public const int MaxPhotos = 40;
    public const int MaxDocuments = 20;
    public const int MaxSignatures = 5;

    /// <summary>The longest side of a stored photo (or a document that is an image).</summary>
    public const int MaxImageSide = 2560;

    /// <summary>The longest side of a thumbnail.</summary>
    public const int ThumbnailSide = 320;

    /// <summary>A decoded image above this many pixels is refused (a decompression bomb).</summary>
    public const long MaxPixels = 60_000_000;

    public const int MaxSignatureWidth = 2000;
    public const int MaxSignatureHeight = 1200;

    /// <summary>The share of the pad that must be ink (0.2 %) for a signature not to count as empty.</summary>
    public const double MinSignatureInk = 0.002;

    public const int PublicPhotoLimitMax = 10;

    /// <summary>How long a soft-deleted file stays in the store before the daily clean-up removes it (R17).</summary>
    public const int PurgeAfterDays = 30;

    /// <summary>How long after the submit a customer may still add photos to the review (R16).</summary>
    public const int ReviewPhotoHours = 24;

    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";
    public const string Webp = "image/webp";
    public const string Pdf = "application/pdf";

    /// <summary>R4: the types a kind accepts (by the first bytes of the file).</summary>
    public static IReadOnlyList<string> AcceptedFor(AttachmentKind kind) => kind switch
    {
        AttachmentKind.Photo => [Jpeg, Png, Webp],
        AttachmentKind.Document => [Pdf, Jpeg, Png, Webp],
        _ => [Png],
    };

    /// <summary>R5: the largest file a kind accepts (a public photo has its own, smaller limit).</summary>
    public static long MaxBytesFor(AttachmentKind kind, AttachmentSource source) => (kind, source) switch
    {
        (AttachmentKind.Photo, AttachmentSource.Public) => MaxPublicPhotoBytes,
        (AttachmentKind.Photo, _) => MaxPhotoBytes,
        (AttachmentKind.Document, _) => MaxDocumentBytes,
        _ => MaxSignatureBytes,
    };

    /// <summary>R6: the live files of one kind an owner may have.</summary>
    public static int MaxCountFor(AttachmentKind kind) => kind switch
    {
        AttachmentKind.Photo => MaxPhotos,
        AttachmentKind.Document => MaxDocuments,
        _ => MaxSignatures,
    };

    /// <summary>R12: the owners a signature can be put on.</summary>
    public static bool CanBeSigned(AttachmentOwnerType owner) =>
        owner is AttachmentOwnerType.Job or AttachmentOwnerType.ServiceTicket or AttachmentOwnerType.Order or AttachmentOwnerType.Survey;
}
