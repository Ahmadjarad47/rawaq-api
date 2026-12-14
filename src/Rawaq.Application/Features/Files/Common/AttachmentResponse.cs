using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>
/// One attachment as the office reads it (spec 15 section 5). No storage key and no URL: the content is <c>GET /files/{id}/content</c> (and <c>/thumbnail</c> when <see cref="HasThumbnail"/>).
/// <see cref="UploadedBy"/> is null for a customer's public upload.
/// </summary>
public sealed record AttachmentResponse(
    Guid Id,
    AttachmentOwnerType OwnerType,
    Guid OwnerId,
    AttachmentKind Kind,
    AttachmentSource Source,
    string OriginalName,
    string ContentType,
    long Size,
    int? Width,
    int? Height,
    string? Caption,
    bool HasThumbnail,
    AttachmentSignerResponse? Signer,
    DateTimeOffset CreatedAt,
    Guid? UploadedBy,
    string? UploadedByName,
    uint Version);
