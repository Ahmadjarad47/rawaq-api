using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Files.Common;

namespace Rawaq.Application.Features.Files.Attachments.Queries.GetAttachmentById;

/// <summary>One live attachment with its version (the ETag a delete needs), with the owner's <c>view</c> permission.</summary>
public sealed record GetAttachmentByIdQuery(Guid Id) : IQuery<AttachmentResponse>;
