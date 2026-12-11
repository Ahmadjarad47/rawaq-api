using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>A way for an outbound message to leave the system by itself (the WhatsApp Cloud API, SMTP). The manual channel has none: an employee sends it.</summary>
public interface IMessageChannel
{
    /// <summary>The channel this implementation serves (<c>whatsapp</c> or <c>email</c>).</summary>
    MessageChannel Channel { get; }

    /// <summary>Sends the message; never throws for a delivery failure (returns it). <paramref name="whatsappTemplateName"/> is the approved Meta template of the message's template.</summary>
    Task<ChannelSendResult> SendAsync(OutboundMessage message, string? whatsappTemplateName, CancellationToken cancellationToken);
}

/// <summary>Whether the channel accepted the message, and if not why (a short text without secrets).</summary>
public sealed record ChannelSendResult(bool Succeeded, string? Error);
