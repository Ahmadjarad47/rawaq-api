using Rawaq.Domain.Files;

namespace Rawaq.Application.Abstractions.Files;

/// <summary>What <see cref="IAttachments"/> tells another part about a live attachment (no storage key: the bytes are served by the API only).</summary>
public sealed record AttachmentInfo(
    Guid Id,
    AttachmentOwnerType OwnerType,
    Guid OwnerId,
    AttachmentKind Kind,
    AttachmentSource Source,
    string OriginalName,
    string ContentType,
    long Size,
    Signer? Signer,
    DateTimeOffset CreatedAt,
    uint Version);
