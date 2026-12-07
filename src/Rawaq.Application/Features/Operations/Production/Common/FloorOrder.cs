namespace Rawaq.Application.Features.Operations.Production.Common;

/// <summary>An order on the factory floor with the customer name (the projection the load and the queue read).</summary>
internal sealed record FloorOrder(Guid Id, string No, string CustomerName, int Doors, DateOnly DueDate, int Stage);
