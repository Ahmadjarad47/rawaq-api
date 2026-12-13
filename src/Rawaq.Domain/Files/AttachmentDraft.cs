namespace Rawaq.Domain.Files;

/// <summary>
/// What <see cref="Attachment.Create"/> needs: the id (chosen before the file is written, since the storage key carries it), the owner, the kind, who uploaded it, the name the browser gave,
/// the optional caption, the stored file and, for a signature, the signer.
/// </summary>
public sealed record AttachmentDraft(
    Guid Id,
    AttachmentOwnerType OwnerType,
    Guid OwnerId,
    AttachmentKind Kind,
    AttachmentSource Source,
    string? OriginalName,
    string? Caption,
    StoredFile File,
    Signer? Signer = null);
