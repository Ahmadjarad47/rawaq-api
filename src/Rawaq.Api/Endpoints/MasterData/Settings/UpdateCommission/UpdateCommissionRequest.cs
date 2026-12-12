namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateCommission;

/// <summary>Commission rates (part 24, R13): the amount in KWD per done delivery job and per done installation job, each 0 to 999.999 with three decimals; 0 is off.</summary>
public sealed record UpdateCommissionRequest(decimal DeliveryPerJob, decimal InstallationPerJob);
