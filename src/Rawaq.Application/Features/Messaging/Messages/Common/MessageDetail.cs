using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Messages.Common;

/// <summary>One outbound message in full: the frozen text, the wa.me link and the delivery state. <c>Version</c> is the ETag.</summary>
public sealed record MessageDetail(
    Guid Id, string? TemplateCode, Guid? CustomerId, string ToName, string? ToPhone, string? ToEmail, MessageChannel Channel, MessageStatus Status, string Lang, string Body,
    string? EmailSubject, string? WaLink, string? SubjectType, Guid? SubjectId, int Attempts, string? LastError, DateTimeOffset QueuedAt, string? QueuedByName, DateTimeOffset? SentAt,
    string? SentByName, uint Version, DateTimeOffset? NextAttemptAt);
