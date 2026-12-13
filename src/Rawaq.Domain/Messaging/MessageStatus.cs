namespace Rawaq.Domain.Messaging;

/// <summary>R13: <c>queued</c> to <c>sent</c> or <c>failed</c> or <c>cancelled</c>; <c>failed</c> back to <c>queued</c> or to <c>sent</c>. Sent and cancelled are final.</summary>
public enum MessageStatus
{
    Queued = 0,
    Sent = 1,
    Failed = 2,
    Cancelled = 3,
}
