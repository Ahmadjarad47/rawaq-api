using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Tracking.Common;

namespace Rawaq.Application.Features.Sales.Tracking.Commands.RevokeTracking;

/// <summary>Part 27 R19: switches the tracking link of the order off (the page and the lookup answer "not found", no tracking message goes out). <c>If-Match</c> on the order.</summary>
public sealed record RevokeTrackingCommand(Guid OrderId, uint ExpectedVersion) : ICommand<OrderTrackingResponse>, ITransactionalCommand;
