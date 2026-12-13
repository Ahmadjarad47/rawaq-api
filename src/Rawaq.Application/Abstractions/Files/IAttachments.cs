using Rawaq.Domain.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Abstractions.Files;

/// <summary>
/// The attachments contract other parts use (spec 15 section 2.4; part 17 first). It never checks permissions: the caller does (the owner's permission, spec 15 section 3).
/// </summary>
public interface IAttachments
{
    /// <summary>The live attachments of the owner, oldest first.</summary>
    Task<IReadOnlyList<AttachmentInfo>> ListAsync(AttachmentOwner owner, CancellationToken cancellationToken);

    /// <summary>The live attachments of the owner (of one kind when given).</summary>
    Task<int> CountAsync(AttachmentOwner owner, AttachmentKind? kind, CancellationToken cancellationToken);

    /// <summary>Whether the owner has a live signature by someone in this role.</summary>
    Task<bool> HasSignatureAsync(AttachmentOwner owner, SignerRole role, CancellationToken cancellationToken);

    /// <summary>
    /// R3 to R9: checks the owner exists, the type (by the first bytes), the size and the live count, processes an image, writes the file and its thumbnail to the store, then saves the row
    /// (it calls <c>SaveChanges</c> itself, and removes the written files when that fails).
    /// </summary>
    Task<Result<AttachmentInfo>> AttachAsync(AttachmentUpload upload, CancellationToken cancellationToken);
}
