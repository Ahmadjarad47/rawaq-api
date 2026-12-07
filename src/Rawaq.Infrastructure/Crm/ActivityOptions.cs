namespace Rawaq.Infrastructure.Crm;

/// <summary>Settings under <c>Activities:</c> (spec 04 R10).</summary>
public sealed class ActivityOptions
{
    public const string Section = "Activities";

    /// <summary>Lines older than this many days are deleted by the nightly job.</summary>
    public int RetentionDays { get; set; } = 180;
}
