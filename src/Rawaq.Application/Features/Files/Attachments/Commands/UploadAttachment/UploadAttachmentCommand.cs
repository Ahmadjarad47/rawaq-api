using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Attachments.Commands.UploadAttachment;

/// <summary>
/// R1 to R9 (spec 15): a photo or a document from the office, on any owner the caller may edit (the owner's <c>edit</c> permission). The content is read up to the limit of the kind; the type comes from
/// its first bytes; an image is re-encoded without EXIF and gets a thumbnail. Signatures have their own command (<c>CaptureSignature</c>).
/// </summary>
public sealed record UploadAttachmentCommand(
    AttachmentOwnerType? OwnerType,
    Guid OwnerId,
    AttachmentKind? Kind,
    string? Caption,
    string? FileName,
    Stream? Content,
    long? Length) : ICommand<AttachmentResponse>;
