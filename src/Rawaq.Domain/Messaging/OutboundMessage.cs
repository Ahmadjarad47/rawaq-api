using Rawaq.Domain.Common;

namespace Rawaq.Domain.Messaging;

/// <summary>
/// A message to a customer (<c>messaging.outbound_messages</c>, spec 18): the text is rendered once when it is queued and never changes (R8). It leaves by hand (<see cref="MessageChannel.Manual"/>, a wa.me link
/// an employee opens and then marks sent), or through the WhatsApp Cloud API or e-mail by the background sender (R22). Never deleted: it is the record of what the company told the customer.
/// </summary>
public sealed class OutboundMessage : Entity
{
    public const int MaxAttempts = 3;

    /// <summary>R22: the wait after the first, second failed attempt (the third one fails the message).</summary>
    public static readonly TimeSpan[] Backoff = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30)];

    private OutboundMessage()
    {
    }

    public string? TemplateCode { get; private set; }

    public Guid? CustomerId { get; private set; }

    public string ToName { get; private set; } = string.Empty;

    public string? ToPhone { get; private set; }

    public string? ToPhoneDigits { get; private set; }

    public string? ToEmail { get; private set; }

    public string Lang { get; private set; } = "ar";

    public MessageChannel Channel { get; private set; }

    public string Body { get; private set; } = string.Empty;

    public string? EmailSubject { get; private set; }

    public MessageStatus Status { get; private set; }

    public string? SubjectType { get; private set; }

    public Guid? SubjectId { get; private set; }

    public string? DedupeKey { get; private set; }

    public short Attempts { get; private set; }

    public string? LastError { get; private set; }

    /// <summary>When the sender may take it (null: now): the hold of a new e-mail, or the wait after a failed attempt.</summary>
    public DateTimeOffset? NextAttemptAt { get; private set; }

    public DateTimeOffset QueuedAt { get; private set; }

    public Guid? QueuedBy { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public Guid? SentBy { get; private set; }

    public static OutboundMessage Queue(
        string? templateCode, Guid? customerId, string toName, string? toPhone, string? toPhoneDigits, string? toEmail, string lang, MessageChannel channel,
        string body, string? emailSubject, string? subjectType, Guid? subjectId, string? dedupeKey, DateTimeOffset now, Guid? by, DateTimeOffset? notBefore = null) =>
        new()
        {
            TemplateCode = templateCode,
            CustomerId = customerId,
            ToName = toName.Trim(),
            ToPhone = toPhone,
            ToPhoneDigits = toPhoneDigits,
            ToEmail = toEmail,
            Lang = lang,
            Channel = channel,
            Body = body,
            EmailSubject = emailSubject,
            Status = MessageStatus.Queued,
            SubjectType = subjectType,
            SubjectId = subjectId,
            DedupeKey = dedupeKey,
            QueuedAt = now,
            NextAttemptAt = notBefore,
            QueuedBy = by,
        };

    /// <summary>R13: <c>queued</c> or <c>failed</c> to <c>sent</c>. An e-mail leaves only through the sender, so nobody marks it by hand (it would be recorded as sent and never go out).</summary>
    public Result MarkSent(DateTimeOffset now, Guid? by)
    {
        if (Channel == MessageChannel.Email || Status is not (MessageStatus.Queued or MessageStatus.Failed))
        {
            return MessageErrors.InvalidTransition;
        }

        Status = MessageStatus.Sent;
        SentAt = now;
        SentBy = by;
        NextAttemptAt = null;
        return Result.Success();
    }

    /// <summary>R13: only a queued message is cancelled.</summary>
    public Result Cancel()
    {
        if (Status != MessageStatus.Queued)
        {
            return MessageErrors.InvalidTransition;
        }

        Status = MessageStatus.Cancelled;
        NextAttemptAt = null;
        return Result.Success();
    }

    /// <summary>The event the message tells about was undone before it left (the order went back a stage, the visit moved): it is cancelled and its key is freed, so the event can announce itself again.</summary>
    public Result Withdraw()
    {
        if (Cancel() is { IsFailure: true } refused)
        {
            return refused;
        }

        DedupeKey = null;
        return Result.Success();
    }

    /// <summary>R13: only a failed message is queued again (the sender gets three new attempts).</summary>
    public Result Retry()
    {
        if (Status != MessageStatus.Failed)
        {
            return MessageErrors.InvalidTransition;
        }

        Status = MessageStatus.Queued;
        Attempts = 0;
        LastError = null;
        NextAttemptAt = null;
        return Result.Success();
    }

    /// <summary>R22: the sender delivered it.</summary>
    public void RecordDelivered(DateTimeOffset now)
    {
        Attempts++;
        Status = MessageStatus.Sent;
        SentAt = now;
        SentBy = null;
        LastError = null;
        NextAttemptAt = null;
    }

    /// <summary>R22: an attempt failed; after the third the message is <c>failed</c>, before it waits 1 then 5 minutes. The error never holds a secret.</summary>
    public void RecordFailure(string error, DateTimeOffset now)
    {
        Attempts++;
        LastError = error.Length <= 500 ? error : error[..499] + "…";
        if (Attempts >= MaxAttempts)
        {
            Status = MessageStatus.Failed;
            NextAttemptAt = null;
        }
        else
        {
            NextAttemptAt = now + Backoff[Attempts - 1];
        }
    }
}
