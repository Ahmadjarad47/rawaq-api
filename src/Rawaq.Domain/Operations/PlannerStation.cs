namespace Rawaq.Domain.Operations;

/// <summary>A station as the planner reads it: whether it works and the doors it does a day.</summary>
public sealed record PlannerStation(Guid Id, bool Active, int DoorsPerDay);
