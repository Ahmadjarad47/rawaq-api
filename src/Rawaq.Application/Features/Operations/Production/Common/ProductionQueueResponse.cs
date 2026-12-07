namespace Rawaq.Application.Features.Operations.Production.Common;

/// <summary>The production queue (spec 08 R5): the capacity of the line, the first working day and one row per order on the floor.</summary>
public sealed record ProductionQueueResponse(int Capacity, DateOnly FirstWorkDay, IReadOnlyList<QueueRowResponse> Rows);
