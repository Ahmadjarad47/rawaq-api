namespace Rawaq.Infrastructure.Messaging;

/// <summary>Settings of the outgoing channels (configuration section <c>Messaging</c>); the secrets come from environment variables. Both channels are off until configured (spec 18 R11).</summary>
public sealed class MessagingOptions
{
    public const string Section = "Messaging";

    public WhatsAppOptions WhatsApp { get; set; } = new();

    public SmtpOptions Smtp { get; set; } = new();

    /// <summary>Seconds between two runs of the sender of outbound messages (R22).</summary>
    public int SenderIntervalSeconds { get; set; } = 30;
}

/// <summary>WhatsApp Cloud API: the phone number id, the access token and the Graph API version.</summary>
public sealed class WhatsAppOptions
{
    public bool Enabled { get; set; }

    public string PhoneNumberId { get; set; } = string.Empty;

    public string AccessToken { get; set; } = string.Empty;

    public string ApiVersion { get; set; } = "v21.0";

    public string BaseUrl { get; set; } = "https://graph.facebook.com";

    public bool IsConfigured => Enabled && PhoneNumberId.Length > 0 && AccessToken.Length > 0;
}

/// <summary>SMTP: the server, the credentials and the sender address.</summary>
public sealed class SmtpOptions
{
    public bool Enabled { get; set; }

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public bool UseSsl { get; set; } = true;

    public string User { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = string.Empty;

    public bool IsConfigured => Enabled && Host.Length > 0 && FromAddress.Length > 0;
}
