namespace Rawaq.Domain.MasterData;

/// <summary>The review settings (part 25): whether requests go out, the days to wait after the installation, the days the link works and the Google review address shown to every customer after the submit.</summary>
public sealed record ReviewSettings(bool Enabled, int DelayDays, int LinkValidDays, string? GoogleReviewUrl)
{
    public const int MaxDelayDays = 14;
    public const int MinLinkValidDays = 7;
    public const int MaxLinkValidDays = 180;
    public const int MaxUrlLength = 300;

    public static ReviewSettings Defaults { get; } = new(true, 1, 60, null);
}
