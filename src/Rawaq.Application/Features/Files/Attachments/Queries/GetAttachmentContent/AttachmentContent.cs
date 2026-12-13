namespace Rawaq.Application.Features.Files.Attachments.Queries.GetAttachmentContent;

/// <summary>The bytes of an attachment (or its thumbnail) to stream back (R10): the open content, its stored type and size, the strong ETag (from the SHA-256) and the file name.</summary>
public sealed record AttachmentContent(Stream Content, string ContentType, long Length, string ETag, string FileName);
