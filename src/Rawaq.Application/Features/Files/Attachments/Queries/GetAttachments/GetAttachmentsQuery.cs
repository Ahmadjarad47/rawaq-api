using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Common;
using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Attachments.Queries.GetAttachments;

/// <summary>
/// The live attachments of one owner, oldest first, with the owner's <c>view</c> permission (R2). For a survey the photos of its openings come too (each item names its owner). Not cached:
/// a small indexed read that follows the uploads.
/// </summary>
public sealed record GetAttachmentsQuery(AttachmentOwnerType? OwnerType, Guid OwnerId, AttachmentKind? Kind) : IQuery<AttachmentListResponse>;
