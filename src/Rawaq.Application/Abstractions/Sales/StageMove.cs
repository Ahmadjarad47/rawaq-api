using Rawaq.Domain.Sales;

namespace Rawaq.Application.Abstractions.Sales;

/// <summary>What <see cref="IOrderStageService.MoveAsync"/> did: the order and the stage and status before and after (equal stages mean nothing changed).</summary>
public sealed record StageMove(string OrderNo, int FromStage, int ToStage, OrderStatus FromStatus, OrderStatus ToStatus);
