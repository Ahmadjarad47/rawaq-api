namespace Rawaq.Domain.MasterData;

/// <summary>The attachment settings (part 15): whether a done delivery or installation job needs the customer's signature (R14), and how many photos a customer may add from a public page (R15, R16; 0 is off).</summary>
public sealed record FileSettings(bool RequireDeliverySignature, bool RequireInstallationSignature, int PublicPhotoLimit)
{
    public const int MaxPublicPhotoLimit = 10;

    public static FileSettings Defaults { get; } = new(false, false, 5);
}
