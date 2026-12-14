namespace Rawaq.Application.Features.Files.Common;

/// <summary>The live attachments of an owner, oldest first (at most 65 per owner, so not paged).</summary>
public sealed record AttachmentListResponse(IReadOnlyList<AttachmentResponse> Items);
