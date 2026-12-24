using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Sales.Tracking.Common;

/// <summary>One tracking message queued for an order (the order page lists them): the template, the status, the channel, when, when a held e-mail leaves, and the ETag that cancels it.</summary>
public sealed record TrackingMessageItem(Guid Id, string TemplateCode, MessageStatus Status, MessageChannel Channel, DateTimeOffset QueuedAt, DateTimeOffset? SentAt, DateTimeOffset? NextAttemptAt, uint Version);
