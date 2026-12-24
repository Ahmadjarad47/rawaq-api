namespace Rawaq.Domain.MasterData;

/// <summary>
/// The order tracking settings (part 27): which customer messages go out on their own (the link when the order is created, each stage the order reaches, a delivery or an installation is booked, the doors are installed),
/// and whether the public tracking page shows the payment state and the remaining amount.
/// </summary>
public sealed record TrackingSettings(bool MsgCreated, bool MsgReady, bool MsgScheduled, bool MsgInstalled, bool ShowBalance, bool MsgProduction = true, bool MsgQuality = true, bool MsgDelivered = true)
{
    public static TrackingSettings Defaults { get; } = new(true, true, true, true, true);
}
