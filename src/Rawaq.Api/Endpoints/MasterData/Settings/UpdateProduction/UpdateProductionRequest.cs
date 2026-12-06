namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateProduction;

/// <summary><c>workingDays</c>: 0 = Sunday ... 6 = Saturday (like JavaScript getDay).</summary>
public sealed record UpdateProductionRequest(IReadOnlyList<int>? WorkingDays, decimal HoursPerDay);
