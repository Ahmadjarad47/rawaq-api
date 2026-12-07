namespace Rawaq.Domain.Operations;

/// <summary>An order in the production queue: when it starts and finishes through the slowest station, how many calendar days after its due date, and its progress.</summary>
public sealed record QueueEntry(Guid OrderId, string No, int Doors, DateOnly DueDate, DateOnly StartDate, DateOnly EtaDate, int LateByDays, int Progress, int Stage);
