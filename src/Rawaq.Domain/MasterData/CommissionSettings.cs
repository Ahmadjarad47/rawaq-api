namespace Rawaq.Domain.MasterData;

/// <summary>The commission rates of part 24: a fixed amount (KWD, three decimals) per done job, by the kind of the team. 0 switches the commission off for that kind.</summary>
public sealed record CommissionSettings(decimal DeliveryPerJob, decimal InstallationPerJob)
{
    public const decimal MaxPerJob = 999.999m;

    public static CommissionSettings Defaults { get; } = new(0m, 0m);
}
