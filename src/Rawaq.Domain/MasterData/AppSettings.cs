using System.Text.RegularExpressions;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Domain.MasterData;

/// <summary>
/// The one settings document (<c>masterdata.settings</c>): door size limits and ready-made sizes, contact details and the production
/// calendar. It has a fixed id; the three pages edit their own part but share one version (one ETag). Each change returns the
/// rules that failed so the screen can show them (R9, R10).
/// </summary>
public sealed partial class AppSettings : AuditableEntity
{
    /// <summary>The id of the only row.</summary>
    public static readonly Guid SingletonId = new("00000000-0000-7000-8000-000000000001");

    public const int MaxPresets = 20;

    private AppSettings()
        : base(SingletonId)
    {
    }

    public int MinW { get; private set; }

    public int MaxW { get; private set; }

    public int MinH { get; private set; }

    public int MaxH { get; private set; }

    public IReadOnlyList<SizePreset> Presets { get; private set; } = [];

    public string ContactPhone { get; private set; } = string.Empty;

    public string ContactWhatsapp { get; private set; } = string.Empty;

    public string ContactEmail { get; private set; } = string.Empty;

    public short[] WorkingDays { get; private set; } = [];

    public decimal HoursPerDay { get; private set; }

    public SizeLimits Sizes => new(MinW, MaxW, MinH, MaxH);

    public ContactInfo Contact => new(ContactPhone, ContactWhatsapp, ContactEmail);

    public ProductionSettings Production => new([.. WorkingDays.Select(d => (int)d)], HoursPerDay);

    /// <summary>The first (seeded) document.</summary>
    public static Result<AppSettings> Create(SizeLimits sizes, IReadOnlyList<SizePreset> presets, ContactInfo contact, ProductionSettings production)
    {
        var settings = new AppSettings();
        var result = settings.UpdateSizes(sizes, presets);
        if (result.IsSuccess)
        {
            result = settings.UpdateContact(contact);
        }

        if (result.IsSuccess)
        {
            result = settings.UpdateProduction(production);
        }

        return result.IsSuccess ? settings : result.Error;
    }

    /// <summary>R9: <c>range</c> (a limit is not positive), <c>order</c> (min not below max), <c>preset</c> (one outside the limits), <c>count</c> (more than 20 presets).</summary>
    public static IReadOnlyList<string> FailedSizeRules(SizeLimits sizes, IReadOnlyList<SizePreset> presets)
    {
        var failed = new List<string>();
        if (new[] { sizes.MinW, sizes.MaxW, sizes.MinH, sizes.MaxH }.Any(v => v <= 0))
        {
            failed.Add("range");
        }
        else if (sizes.MinW >= sizes.MaxW || sizes.MinH >= sizes.MaxH)
        {
            failed.Add("order");
        }

        if (presets.Any(p => p.W < sizes.MinW || p.W > sizes.MaxW || p.H < sizes.MinH || p.H > sizes.MaxH))
        {
            failed.Add("preset");
        }

        if (presets.Count > MaxPresets)
        {
            failed.Add("count");
        }

        return failed;
    }

    public static IReadOnlyList<string> FailedContactRules(ContactInfo contact)
    {
        var failed = new List<string>();
        if ((contact.Phone?.Trim().Length ?? 0) is < 5 or > 30)
        {
            failed.Add("phone");
        }

        if (contact.Whatsapp is null || !WhatsappPattern().IsMatch(contact.Whatsapp.Trim()))
        {
            failed.Add("whatsapp");
        }

        if (!EmailRules.IsValid(contact.Email))
        {
            failed.Add("email");
        }

        return failed;
    }

    public static IReadOnlyList<string> FailedProductionRules(ProductionSettings production)
    {
        var failed = new List<string>();
        var days = production.WorkingDays;
        if (days is null || days.Count is < 1 or > 7 || days.Any(d => d is < 0 or > 6) || days.Distinct().Count() != days.Count)
        {
            failed.Add("days");
        }

        if (production.HoursPerDay is < 1 or > 24 || decimal.Round(production.HoursPerDay, 1) != production.HoursPerDay)
        {
            failed.Add("hours");
        }

        return failed;
    }

    public Result UpdateSizes(SizeLimits sizes, IReadOnlyList<SizePreset> presets)
    {
        presets ??= [];
        if (FailedSizeRules(sizes, presets) is { Count: > 0 } failed)
        {
            return SettingsErrors.SizesInvalid(failed);
        }

        (MinW, MaxW, MinH, MaxH) = (sizes.MinW, sizes.MaxW, sizes.MinH, sizes.MaxH);
        Presets = [.. presets];
        return Result.Success();
    }

    public Result UpdateContact(ContactInfo contact)
    {
        if (FailedContactRules(contact) is { Count: > 0 } failed)
        {
            return SettingsErrors.ContactInvalid(failed);
        }

        (ContactPhone, ContactWhatsapp, ContactEmail) = (contact.Phone.Trim(), contact.Whatsapp.Trim(), contact.Email.Trim());
        return Result.Success();
    }

    public Result UpdateProduction(ProductionSettings production)
    {
        if (FailedProductionRules(production) is { Count: > 0 } failed)
        {
            return SettingsErrors.ProductionInvalid(failed);
        }

        WorkingDays = [.. production.WorkingDays.Order().Select(d => (short)d)];
        HoursPerDay = production.HoursPerDay;
        return Result.Success();
    }

    [GeneratedRegex(@"^\d{8,15}$")]
    private static partial Regex WhatsappPattern();
}
