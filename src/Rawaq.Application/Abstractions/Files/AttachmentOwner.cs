using Rawaq.Domain.Files;

namespace Rawaq.Application.Abstractions.Files;

/// <summary>The record an attachment belongs to: its kind and its id (spec 15 section 2.4).</summary>
public sealed record AttachmentOwner(AttachmentOwnerType Type, Guid Id);
