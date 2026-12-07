namespace Rawaq.Application.Features.Operations.Quality.Common;

/// <summary>An order waiting for its quality check (active, stage 2) with the number of times it was rejected.</summary>
public sealed record QualityQueueRow(Guid OrderId, string OrderNo, string CustomerName, int Doors, DateOnly DueDate, int Rejects);
