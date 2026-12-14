namespace Rawaq.Api.Endpoints.Aftersales.Common;

/// <summary>Body of taking a door out of service: why (removed, replaced...), 3 to 200 characters.</summary>
public sealed record DeactivateDoorUnitRequest(string? Reason);
