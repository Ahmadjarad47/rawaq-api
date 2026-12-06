namespace Rawaq.Domain.MasterData;

/// <summary>Working days (0 = Sunday ... 6 = Saturday, like JavaScript <c>getDay()</c>) and working hours per day.</summary>
public sealed record ProductionSettings(IReadOnlyList<int> WorkingDays, decimal HoursPerDay);
