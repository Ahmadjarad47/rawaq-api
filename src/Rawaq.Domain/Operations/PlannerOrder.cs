namespace Rawaq.Domain.Operations;

/// <summary>An order on the factory floor as the planner reads it: its number (the tie-break of the queue), the doors, the due date and the stage.</summary>
public sealed record PlannerOrder(Guid Id, string No, int Doors, DateOnly DueDate, int Stage);
