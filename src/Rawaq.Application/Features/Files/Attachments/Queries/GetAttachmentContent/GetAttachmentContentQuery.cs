using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Files.Attachments.Queries.GetAttachmentContent;

/// <summary>
/// R10 (spec 15): the content of a live attachment, or its JPEG thumbnail (<paramref name="Thumbnail"/>; a PDF has none: <c>Attachment.NoThumbnail</c>), with the owner's <c>view</c> permission.
/// The ETag is the first 32 hex characters of the SHA-256 of the stored file (<c>t-</c> before it for the thumbnail).
/// </summary>
public sealed record GetAttachmentContentQuery(Guid Id, bool Thumbnail) : IQuery<AttachmentContent>;
