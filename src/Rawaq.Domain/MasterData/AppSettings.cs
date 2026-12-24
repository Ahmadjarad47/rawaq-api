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

    public decimal EfficiencyPct { get; private set; } = 100m;

    public int SetupMinutesPerOrder { get; private set; }

    public decimal WaitHours { get; private set; }

    public decimal ReworkPct { get; private set; }

    public int DeliveryDays { get; private set; } = 1;

    public int BigOrderDoors { get; private set; } = 30;

    public int BigOrderDeliveryDays { get; private set; } = 2;

    public int MinLeadDays { get; private set; }

    public int DefaultSupplierLeadDays { get; private set; } = 5;

    public string CompanyNameAr { get; private set; } = CompanyInfo.Defaults.NameAr;

    public string CompanyNameEn { get; private set; } = CompanyInfo.Defaults.NameEn;

    public string CompanyAddressAr { get; private set; } = CompanyInfo.Defaults.AddressAr;

    public string CompanyAddressEn { get; private set; } = CompanyInfo.Defaults.AddressEn;

    public string? CompanyCrNo { get; private set; }

    public string? DocumentNoteAr { get; private set; }

    public string? DocumentNoteEn { get; private set; }

    public short DailyTasksHour { get; private set; } = 7;

    public bool DigestEnabled { get; private set; } = true;

    public bool DigestEmail { get; private set; }

    public string CustomerMessageLang { get; private set; } = "ar";

    public decimal MinMarginPercent { get; private set; } = 25m;

    public short MarginLookbackDays { get; private set; } = 30;

    public bool CostFromReceipt { get; private set; } = true;

    public MarginSettings Margin => new(MinMarginPercent, MarginLookbackDays, CostFromReceipt);
    public short QuoteValidDays { get; private set; } = 14;

    public short QuoteFollowupDays { get; private set; } = 2;

    public short QuoteExpiringDays { get; private set; } = 3;

    public short QuoteReminderMax { get; private set; } = 2;

    public MessagingSettings Messaging => new(DailyTasksHour, DigestEnabled, DigestEmail, CustomerMessageLang);

    public QuoteSettings Quotes => new(QuoteValidDays, QuoteFollowupDays, QuoteExpiringDays, QuoteReminderMax);
    /// <summary>Part 19: the warranty months of a door whose family has none (0 to 120).</summary>
    public short WarrantyDefaultMonths { get; private set; } = 12;

    /// <summary>Part 19: the months between maintenance reminders (0 to 60, 0 is off).</summary>
    public short MaintenanceIntervalMonths { get; private set; } = 12;

    public AftersalesSettings Aftersales => new(WarrantyDefaultMonths, MaintenanceIntervalMonths);

    /// <summary>Part 25: whether review requests are sent after an installation.</summary>
    public bool ReviewRequestsEnabled { get; private set; } = true;

    /// <summary>Part 25: the days between the installation and the request message (0 to 14).</summary>
    public short ReviewRequestDelayDays { get; private set; } = 1;

    /// <summary>Part 25: the days a review link works (7 to 180).</summary>
    public short ReviewLinkValidDays { get; private set; } = 60;

    /// <summary>Part 25: the Google review page shown to every customer after the submit; <c>https://</c> only, null when not set.</summary>
    public string? GoogleReviewUrl { get; private set; }

    public ReviewSettings Reviews => new(ReviewRequestsEnabled, ReviewRequestDelayDays, ReviewLinkValidDays, GoogleReviewUrl);
    /// <summary>Part 24: the commission per done delivery job (KWD, three decimals; 0 is off).</summary>
    public decimal CommissionDeliveryPerJob { get; private set; }

    /// <summary>Part 24: the commission per done installation job (KWD, three decimals; 0 is off).</summary>
    public decimal CommissionInstallationPerJob { get; private set; }

    public CommissionSettings Commission => new(CommissionDeliveryPerJob, CommissionInstallationPerJob);

    /// <summary>Part 27: the tracking link message when an order is created.</summary>
    public bool TrackingMsgCreated { get; private set; } = true;

    /// <summary>Part 27: the "your order is ready" message (stage 3).</summary>
    public bool TrackingMsgReady { get; private set; } = true;

    /// <summary>Part 27: the message when a delivery or an installation is booked or moved.</summary>
    public bool TrackingMsgScheduled { get; private set; } = true;

    /// <summary>Part 27: the "installed" message with the warranty links (stage 5).</summary>
    public bool TrackingMsgInstalled { get; private set; } = true;

    /// <summary>Part 27: the "production started" e-mail (stage 1).</summary>
    public bool TrackingMsgProduction { get; private set; } = true;

    /// <summary>Part 27: the "in quality check" e-mail (stage 2).</summary>
    public bool TrackingMsgQuality { get; private set; } = true;

    /// <summary>Part 27: the "doors delivered" e-mail (stage 4).</summary>
    public bool TrackingMsgDelivered { get; private set; } = true;

    /// <summary>Part 27: whether the public tracking page shows the payment state and the remaining amount.</summary>
    public bool TrackingShowBalance { get; private set; } = true;

    public TrackingSettings Tracking => new(
        TrackingMsgCreated, TrackingMsgReady, TrackingMsgScheduled, TrackingMsgInstalled, TrackingShowBalance, TrackingMsgProduction, TrackingMsgQuality, TrackingMsgDelivered);

    public SizeLimits Sizes => new(MinW, MaxW, MinH, MaxH);

    public ContactInfo Contact => new(ContactPhone, ContactWhatsapp, ContactEmail);

    public CompanyInfo Company => new(CompanyNameAr, CompanyNameEn, CompanyAddressAr, CompanyAddressEn, CompanyCrNo, DocumentNoteAr, DocumentNoteEn);

    public ProductionSettings Production => new([.. WorkingDays.Select(d => (int)d)], HoursPerDay);

    public PlanningSettings Planning => new(
        EfficiencyPct, SetupMinutesPerOrder, WaitHours, ReworkPct, DeliveryDays, BigOrderDoors, BigOrderDeliveryDays, MinLeadDays, DefaultSupplierLeadDays);

    /// <summary>The first (seeded) document. <paramref name="planning"/> defaults to <see cref="PlanningSettings.Defaults"/>.</summary>
    public static Result<AppSettings> Create(
        SizeLimits sizes, IReadOnlyList<SizePreset> presets, ContactInfo contact, ProductionSettings production, PlanningSettings? planning = null, CompanyInfo? company = null)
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

        if (result.IsSuccess)
        {
            result = settings.UpdatePlanning(planning ?? PlanningSettings.Defaults);
        }

        if (result.IsSuccess)
        {
            result = settings.UpdateCompany(company ?? CompanyInfo.Defaults);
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

    /// <summary>
    /// R1 (part 12): <c>efficiency</c> 50..100, <c>setup</c> 0..1440, <c>wait</c> 0..240, <c>rework</c> 0..50, <c>delivery</c> 0..30,
    /// <c>bigOrderDoors</c> 1..10000, <c>bigOrderDelivery</c> (not below delivery days, at most 30), <c>minLead</c> 0..120, <c>supplierLead</c> 0..365.
    /// </summary>
    public static IReadOnlyList<string> FailedPlanningRules(PlanningSettings p)
    {
        var failed = new List<string>();
        if (p.EfficiencyPct is < 50 or > 100 || decimal.Round(p.EfficiencyPct, 2) != p.EfficiencyPct)
        {
            failed.Add("efficiency");
        }

        if (p.SetupMinutesPerOrder is < 0 or > 1440)
        {
            failed.Add("setup");
        }

        if (p.WaitHours is < 0 or > 240 || decimal.Round(p.WaitHours, 2) != p.WaitHours)
        {
            failed.Add("wait");
        }

        if (p.ReworkPct is < 0 or > 50 || decimal.Round(p.ReworkPct, 2) != p.ReworkPct)
        {
            failed.Add("rework");
        }

        if (p.DeliveryDays is < 0 or > 30)
        {
            failed.Add("delivery");
        }

        if (p.BigOrderDoors is < 1 or > 10000)
        {
            failed.Add("bigOrderDoors");
        }

        if (p.BigOrderDeliveryDays < p.DeliveryDays || p.BigOrderDeliveryDays > 30)
        {
            failed.Add("bigOrderDelivery");
        }

        if (p.MinLeadDays is < 0 or > 120)
        {
            failed.Add("minLead");
        }

        if (p.DefaultSupplierLeadDays is < 0 or > 365)
        {
            failed.Add("supplierLead");
        }

        return failed;
    }

    /// <summary>R10 (part 13): <c>name</c> (Arabic or English outside 2..120), <c>address</c> (over 300), <c>crNo</c> (over 40), <c>note</c> (over 500).</summary>
    public static IReadOnlyList<string> FailedCompanyRules(CompanyInfo company)
    {
        var failed = new List<string>();
        if (company.NameAr?.Trim().Length is not (>= CompanyInfo.NameMinLength and <= CompanyInfo.NameMaxLength)
            || company.NameEn?.Trim().Length is not (>= CompanyInfo.NameMinLength and <= CompanyInfo.NameMaxLength))
        {
            failed.Add("name");
        }

        if ((company.AddressAr?.Trim().Length ?? 0) > CompanyInfo.AddressMaxLength || (company.AddressEn?.Trim().Length ?? 0) > CompanyInfo.AddressMaxLength)
        {
            failed.Add("address");
        }

        if ((company.CrNo?.Trim().Length ?? 0) > CompanyInfo.CrNoMaxLength)
        {
            failed.Add("crNo");
        }

        if ((company.NoteAr?.Trim().Length ?? 0) > CompanyInfo.NoteMaxLength || (company.NoteEn?.Trim().Length ?? 0) > CompanyInfo.NoteMaxLength)
        {
            failed.Add("note");
        }

        return failed;
    }

    /// <summary>R21 (part 18): <c>dailyTasksHour</c> 0..23, <c>customerMessageLang</c> ar or en.</summary>
    public static IReadOnlyList<string> FailedMessagingRules(MessagingSettings m)
    {
        var failed = new List<string>();
        if (m.DailyTasksHour is < 0 or > 23)
        {
            failed.Add("dailyTasksHour");
        }

        if (m.CustomerMessageLang is not ("ar" or "en"))
        {
            failed.Add("customerMessageLang");
        }

        return failed;
    }

    /// <summary>R15 (part 23): <c>min</c> 0..90 with at most two decimals, <c>lookback</c> 1..365.</summary>
    public static IReadOnlyList<string> FailedMarginRules(MarginSettings m)
    {
        var failed = new List<string>();
        if (m.MinMarginPercent is < 0 or > 90 || decimal.Round(m.MinMarginPercent, 2) != m.MinMarginPercent)
        {
            failed.Add("min");
        }

        if (m.LookbackDays is < 1 or > 365)
        {
            failed.Add("lookback");
        }

        return failed;
    }

    /// <summary>R16 (part 22): <c>quoteValidDays</c> 1..90, <c>quoteFollowupDays</c> 1..30, <c>quoteExpiringDays</c> 0..14, <c>quoteReminderMax</c> 0..5.</summary>
    public static IReadOnlyList<string> FailedQuoteRules(QuoteSettings q)
    {
        var failed = new List<string>();
        if (q.ValidDays is < 1 or > 90)
        {
            failed.Add("quoteValidDays");
        }

        if (q.FollowupDays is < 1 or > 30)
        {
            failed.Add("quoteFollowupDays");
        }

        if (q.ExpiringDays is < 0 or > 14)
        {
            failed.Add("quoteExpiringDays");
        }

        if (q.ReminderMax is < 0 or > 5)
        {
            failed.Add("quoteReminderMax");
        }

        return failed;
    }

    public Result UpdateMargin(MarginSettings margin)
    {
        if (FailedMarginRules(margin) is { Count: > 0 } failed)
        {
            return SettingsErrors.MarginInvalid(failed);
        }

        (MinMarginPercent, MarginLookbackDays, CostFromReceipt) = (margin.MinMarginPercent, (short)margin.LookbackDays, margin.CostFromReceipt);
        return Result.Success();
    }

    public Result UpdateQuotes(QuoteSettings quotes)
    {
        if (FailedQuoteRules(quotes) is { Count: > 0 } failed)
        {
            return SettingsErrors.QuotesInvalid(failed);
        }

        (QuoteValidDays, QuoteFollowupDays, QuoteExpiringDays, QuoteReminderMax) = ((short)quotes.ValidDays, (short)quotes.FollowupDays, (short)quotes.ExpiringDays, (short)quotes.ReminderMax);
        return Result.Success();
    }

    public Result UpdateMessaging(MessagingSettings messaging)
    {
        if (FailedMessagingRules(messaging) is { Count: > 0 } failed)
        {
            return SettingsErrors.MessagingInvalid(failed);
        }

        (DailyTasksHour, DigestEnabled, DigestEmail, CustomerMessageLang) = ((short)messaging.DailyTasksHour, messaging.DigestEnabled, messaging.DigestEmail, messaging.CustomerMessageLang);
        return Result.Success();
    }

    /// <summary>R4 (part 19): <c>warrantyDefaultMonths</c> 0..120, <c>maintenanceIntervalMonths</c> 0..60.</summary>
    public static IReadOnlyList<string> FailedAftersalesRules(AftersalesSettings a)
    {
        var failed = new List<string>();
        if (a.WarrantyDefaultMonths is < 0 or > AftersalesSettings.MaxWarrantyMonths)
        {
            failed.Add("warrantyDefaultMonths");
        }

        if (a.MaintenanceIntervalMonths is < 0 or > AftersalesSettings.MaxMaintenanceIntervalMonths)
        {
            failed.Add("maintenanceIntervalMonths");
        }

        return failed;
    }

    /// <summary>R13 (part 24): <c>delivery</c> and <c>installation</c> each 0..999.999 with at most three decimals.</summary>
    public static IReadOnlyList<string> FailedCommissionRules(CommissionSettings c)
    {
        var failed = new List<string>();
        if (!ValidRate(c.DeliveryPerJob))
        {
            failed.Add("delivery");
        }

        if (!ValidRate(c.InstallationPerJob))
        {
            failed.Add("installation");
        }

        return failed;

        static bool ValidRate(decimal v) => v is >= 0 and <= CommissionSettings.MaxPerJob && decimal.Round(v, 3) == v;
    }

    public Result UpdateCommission(CommissionSettings commission)
    {
        if (FailedCommissionRules(commission) is { Count: > 0 } failed)
        {
            return SettingsErrors.CommissionInvalid(failed);
        }

        (CommissionDeliveryPerJob, CommissionInstallationPerJob) = (commission.DeliveryPerJob, commission.InstallationPerJob);
        return Result.Success();
    }

    public Result UpdateAftersales(AftersalesSettings aftersales)
    {
        if (FailedAftersalesRules(aftersales) is { Count: > 0 } failed)
        {
            return SettingsErrors.AftersalesInvalid(failed);
        }

        (WarrantyDefaultMonths, MaintenanceIntervalMonths) = ((short)aftersales.WarrantyDefaultMonths, (short)aftersales.MaintenanceIntervalMonths);
        return Result.Success();
    }

    /// <summary>R15 (part 25): <c>delayDays</c> 0..14, <c>linkValidDays</c> 7..180, <c>googleReviewUrl</c> an <c>https://</c> address up to 300 characters (or empty).</summary>
    public static IReadOnlyList<string> FailedReviewRules(ReviewSettings r)
    {
        var failed = new List<string>();
        if (r.DelayDays is < 0 or > ReviewSettings.MaxDelayDays)
        {
            failed.Add("delayDays");
        }

        if (r.LinkValidDays is < ReviewSettings.MinLinkValidDays or > ReviewSettings.MaxLinkValidDays)
        {
            failed.Add("linkValidDays");
        }

        if (Clean(r.GoogleReviewUrl) is { } url
            && (url.Length > ReviewSettings.MaxUrlLength || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(uri.Host)))
        {
            failed.Add("googleReviewUrl");
        }

        return failed;
    }

    public Result UpdateReviews(ReviewSettings reviews)
    {
        if (FailedReviewRules(reviews) is { Count: > 0 } failed)
        {
            return SettingsErrors.ReviewsInvalid(failed);
        }

        (ReviewRequestsEnabled, ReviewRequestDelayDays, ReviewLinkValidDays, GoogleReviewUrl) = (reviews.Enabled, (short)reviews.DelayDays, (short)reviews.LinkValidDays, Clean(reviews.GoogleReviewUrl));
        return Result.Success();
    }

    public Result UpdateCompany(CompanyInfo company)
    {
        if (FailedCompanyRules(company) is { Count: > 0 } failed)
        {
            return SettingsErrors.CompanyInvalid(failed);
        }

        (CompanyNameAr, CompanyNameEn) = (company.NameAr.Trim(), company.NameEn.Trim());
        (CompanyAddressAr, CompanyAddressEn) = (company.AddressAr?.Trim() ?? string.Empty, company.AddressEn?.Trim() ?? string.Empty);
        CompanyCrNo = Clean(company.CrNo);
        (DocumentNoteAr, DocumentNoteEn) = (Clean(company.NoteAr), Clean(company.NoteEn));
        return Result.Success();
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    public Result UpdatePlanning(PlanningSettings planning)
    {
        if (FailedPlanningRules(planning) is { Count: > 0 } failed)
        {
            return SettingsErrors.PlanningInvalid(failed);
        }

        (EfficiencyPct, SetupMinutesPerOrder, WaitHours, ReworkPct) = (planning.EfficiencyPct, planning.SetupMinutesPerOrder, planning.WaitHours, planning.ReworkPct);
        (DeliveryDays, BigOrderDoors, BigOrderDeliveryDays) = (planning.DeliveryDays, planning.BigOrderDoors, planning.BigOrderDeliveryDays);
        (MinLeadDays, DefaultSupplierLeadDays) = (planning.MinLeadDays, planning.DefaultSupplierLeadDays);
        return Result.Success();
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

    /// <summary>Part 27: the tracking switches; every combination is valid.</summary>
    public Result UpdateTracking(TrackingSettings tracking)
    {
        (TrackingMsgCreated, TrackingMsgReady, TrackingMsgScheduled, TrackingMsgInstalled, TrackingShowBalance) =
            (tracking.MsgCreated, tracking.MsgReady, tracking.MsgScheduled, tracking.MsgInstalled, tracking.ShowBalance);
        (TrackingMsgProduction, TrackingMsgQuality, TrackingMsgDelivered) = (tracking.MsgProduction, tracking.MsgQuality, tracking.MsgDelivered);
        return Result.Success();
    }

    /// <summary>Part 15: a done delivery job needs the customer's signature.</summary>
    public bool RequireDeliverySignature { get; private set; }

    /// <summary>Part 15: a done installation job needs the customer's signature.</summary>
    public bool RequireInstallationSignature { get; private set; }

    /// <summary>Part 15: the photos a customer may add from a public page (0 to 10, 0 is off).</summary>
    public short PublicPhotoLimit { get; private set; } = 5;

    public FileSettings Files => new(RequireDeliverySignature, RequireInstallationSignature, PublicPhotoLimit);

    /// <summary>Part 15: <c>publicPhotoLimit</c> 0..10.</summary>
    public static IReadOnlyList<string> FailedFileRules(FileSettings f) =>
        f.PublicPhotoLimit is < 0 or > FileSettings.MaxPublicPhotoLimit ? ["publicPhotoLimit"] : [];

    public Result UpdateFiles(FileSettings files)
    {
        if (FailedFileRules(files) is { Count: > 0 } failed)
        {
            return SettingsErrors.FilesInvalid(failed);
        }

        (RequireDeliverySignature, RequireInstallationSignature, PublicPhotoLimit) = (files.RequireDeliverySignature, files.RequireInstallationSignature, (short)files.PublicPhotoLimit);
        return Result.Success();
    }

    [GeneratedRegex(@"^\d{8,15}$")]
    private static partial Regex WhatsappPattern();
}
