using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Tracking.Common;

namespace Rawaq.Application.Features.Sales.Tracking.Commands.SendTrackingLink;

/// <summary>
/// Part 27 R18: queues the tracking link message for the customer of the order now (<c>orders.edit</c>). Two presses on one day for the same link give the same message (<c>duplicate</c>).
/// A cancelled order is <c>Tracking.OrderCancelled</c>, a switched-off link <c>Tracking.Disabled</c>, a customer with no usable phone <c>Tracking.NoRecipient</c>, a template that is off <c>Tracking.TemplateInactive</c>.
/// </summary>
public sealed record SendTrackingLinkCommand(Guid OrderId) : ICommand<TrackingSendResponse>, ITransactionalCommand;
