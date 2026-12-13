using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Messages.Common;

/// <summary>A queued message: its id, channel, the rendered text, the wa.me link (manual and WhatsApp) and the ETag.</summary>
public sealed record SendMessageResponse(Guid Id, MessageChannel Channel, MessageStatus Status, string? WaLink, string Body, uint Version);
