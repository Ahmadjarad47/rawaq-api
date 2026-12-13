namespace Rawaq.Application.Features.Files.Common;

/// <summary>What a caller does with the attachments of an owner (spec 15 section 3): read (list, download), write (upload, sign, delete a photo or document) or delete a signature.</summary>
internal enum OwnerAction
{
    Read,
    Write,
    DeleteSignature,
}
