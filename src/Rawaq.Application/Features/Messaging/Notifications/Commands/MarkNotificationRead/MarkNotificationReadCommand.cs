using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Messaging.Notifications.Commands.MarkNotificationRead;

/// <summary>R4: marks one notification read for the caller. A notification the caller may not see is <c>Notification.NotFound</c> (404). Marking twice is fine.</summary>
public sealed record MarkNotificationReadCommand(Guid Id) : ICommand, ITransactionalCommand;
