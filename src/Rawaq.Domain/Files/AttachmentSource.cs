namespace Rawaq.Domain.Files;

/// <summary>Who uploaded the file: a signed-in member of staff, or a customer through a public page (a door page or a review link, R15 and R16).</summary>
public enum AttachmentSource
{
    Staff,
    Public,
}
