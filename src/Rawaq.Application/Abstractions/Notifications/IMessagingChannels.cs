namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>Which outgoing channels the server is configured for (<c>Messaging:WhatsApp</c>, <c>Messaging:Smtp</c>); both are off until keys are set (R11).</summary>
public interface IMessagingChannels
{
    /// <summary>The WhatsApp Cloud API is configured and enabled.</summary>
    bool WhatsAppEnabled { get; }

    /// <summary>SMTP is configured and enabled.</summary>
    bool EmailEnabled { get; }
}

/// <summary>The channel flags as the settings response shows them (set once when the server starts).</summary>
public static class MessagingChannelStatus
{
    /// <summary>WhatsApp Cloud API enabled.</summary>
    public static bool WhatsApp { get; set; }

    /// <summary>SMTP enabled.</summary>
    public static bool Email { get; set; }
}
