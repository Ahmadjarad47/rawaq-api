using Microsoft.Extensions.Options;
using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Infrastructure.Messaging;

/// <summary><see cref="IMessagingChannels"/> from the configuration; also publishes the flags for the settings response.</summary>
public sealed class MessagingChannels : IMessagingChannels
{
    public MessagingChannels(IOptions<MessagingOptions> options)
    {
        WhatsAppEnabled = options.Value.WhatsApp.IsConfigured;
        EmailEnabled = options.Value.Smtp.IsConfigured;
        MessagingChannelStatus.WhatsApp = WhatsAppEnabled;
        MessagingChannelStatus.Email = EmailEnabled;
    }

    public bool WhatsAppEnabled { get; }

    public bool EmailEnabled { get; }
}
