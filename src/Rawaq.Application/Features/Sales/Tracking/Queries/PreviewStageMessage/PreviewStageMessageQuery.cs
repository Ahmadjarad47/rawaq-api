using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Tracking.Common;

namespace Rawaq.Application.Features.Sales.Tracking.Queries.PreviewStageMessage;

/// <summary>Part 27: the customer message an order would send on reaching a stage, for the confirmation of the stage change (<c>orders.edit</c>). Adds nothing. An unknown order is <c>Order.NotFound</c>.</summary>
public sealed record PreviewStageMessageQuery(Guid OrderId, int Stage) : IQuery<StageMessagePreviewResponse>;
