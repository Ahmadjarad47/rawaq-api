namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>What <see cref="ICustomerMessenger.QueueAsync"/> did.</summary>
public enum QueueOutcome
{
    /// <summary>A new message was added.</summary>
    Queued = 0,

    /// <summary>The dedupe key already has a message: nothing was added, the old message is returned.</summary>
    Duplicate = 1,

    /// <summary>The template is switched off (R9).</summary>
    TemplateInactive = 2,

    /// <summary>No usable phone (R10) or e-mail.</summary>
    NoRecipient = 3,

    /// <summary>The rendered text is over 1000 characters (R8).</summary>
    TooLong = 4,
}
