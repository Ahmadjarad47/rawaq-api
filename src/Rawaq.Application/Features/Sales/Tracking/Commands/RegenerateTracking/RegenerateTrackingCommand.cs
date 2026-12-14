using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Tracking.Common;

namespace Rawaq.Application.Features.Sales.Tracking.Commands.RegenerateTracking;

/// <summary>Part 27 R19: a new tracking link for the order; the old one stops at once. <c>If-Match</c> on the order (stale is 412).</summary>
public sealed record RegenerateTrackingCommand(Guid OrderId, uint ExpectedVersion) : ICommand<OrderTrackingResponse>, ITransactionalCommand;
