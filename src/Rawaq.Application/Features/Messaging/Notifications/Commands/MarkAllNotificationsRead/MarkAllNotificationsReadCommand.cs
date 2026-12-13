using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Messaging.Notifications.Commands.MarkAllNotificationsRead;

/// <summary>Marks every notification the caller may see read; with <c>Before</c> only those created up to that moment.</summary>
public sealed record MarkAllNotificationsReadCommand(DateTimeOffset? Before) : ICommand, ITransactionalCommand;
