namespace Rawaq.Domain.Files;

/// <summary>What an attachment is (spec 15 section 2.1): a photo, a document (a PDF or a scanned image) or a signature drawn on a pad. Kebab-case in the API and the database.</summary>
public enum AttachmentKind
{
    Photo,
    Document,
    Signature,
}
