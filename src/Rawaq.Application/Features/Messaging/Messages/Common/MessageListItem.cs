using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Messages.Common;

/// <summary>A row of the outbound messages log (<c>Preview</c> is the first 80 characters). <c>WaLink</c> is set for manual and WhatsApp messages. <c>Version</c> is the ETag.</summary>
public sealed record MessageListItem(
    Guid Id, string? TemplateCode, Guid? CustomerId, string ToName, string? ToPhone, MessageChannel Channel, MessageStatus Status, string Lang, string Preview,
    string? SubjectType, Guid? SubjectId, DateTimeOffset QueuedAt, string? QueuedByName, DateTimeOffset? SentAt, string? WaLink, uint Version);
