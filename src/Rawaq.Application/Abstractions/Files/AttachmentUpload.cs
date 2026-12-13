using Rawaq.Domain.Files;

namespace Rawaq.Application.Abstractions.Files;

/// <summary>
/// One file to attach (spec 15 section 2.4): the owner, the kind, who sends it, the name the browser gave, an optional caption, the content (read up to the limit of the kind plus one byte)
/// with its declared length when known, and the signer of a signature.
/// </summary>
public sealed record AttachmentUpload(
    AttachmentOwner Owner,
    AttachmentKind Kind,
    AttachmentSource Source,
    string? FileName,
    string? Caption,
    Stream Content,
    long? Length,
    Signer? Signer = null);
