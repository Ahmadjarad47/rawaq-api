using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.MasterData;

namespace Rawaq.Infrastructure.Persistence.Configurations.MasterData;

internal sealed class AppSettingsConfiguration : IEntityTypeConfiguration<AppSettings>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<AppSettings> builder)
    {
        builder.ToTable("settings", Schemas.MasterData, t =>
        {
            t.HasCheckConstraint("ck_settings_singleton", $"id = '{AppSettings.SingletonId}'");
            t.HasCheckConstraint("ck_settings_sizes", "min_w > 0 AND min_h > 0 AND min_w < max_w AND min_h < max_h");
            t.HasCheckConstraint("ck_settings_presets", $"jsonb_typeof(presets) = 'array' AND jsonb_array_length(presets) <= {AppSettings.MaxPresets}");
            t.HasCheckConstraint("ck_settings_company", "char_length(company_name_ar) BETWEEN 2 AND 120 AND char_length(company_name_en) BETWEEN 2 AND 120 AND char_length(company_address_ar) <= 300 AND char_length(company_address_en) <= 300");
            t.HasCheckConstraint("ck_settings_company_texts", "char_length(company_cr_no) <= 40 AND char_length(document_note_ar) <= 500 AND char_length(document_note_en) <= 500");
            t.HasCheckConstraint("ck_settings_contact_phone", "char_length(contact_phone) BETWEEN 5 AND 30");
            t.HasCheckConstraint("ck_settings_contact_whatsapp", "contact_whatsapp ~ '^[0-9]{8,15}$'");
            t.HasCheckConstraint("ck_settings_working_days", "cardinality(working_days) BETWEEN 1 AND 7 AND working_days <@ ARRAY[0,1,2,3,4,5,6]::smallint[]");
            t.HasCheckConstraint("ck_settings_hours_per_day", "hours_per_day BETWEEN 1 AND 24");
            t.HasCheckConstraint("ck_settings_efficiency_pct", "efficiency_pct BETWEEN 50 AND 100");
            t.HasCheckConstraint("ck_settings_setup_minutes_per_order", "setup_minutes_per_order BETWEEN 0 AND 1440");
            t.HasCheckConstraint("ck_settings_wait_hours", "wait_hours BETWEEN 0 AND 240");
            t.HasCheckConstraint("ck_settings_rework_pct", "rework_pct BETWEEN 0 AND 50");
            t.HasCheckConstraint("ck_settings_delivery_days", "delivery_days BETWEEN 0 AND 30");
            t.HasCheckConstraint("ck_settings_big_order_doors", "big_order_doors BETWEEN 1 AND 10000");
            t.HasCheckConstraint("ck_settings_big_order_delivery_days", "big_order_delivery_days BETWEEN delivery_days AND 30");
            t.HasCheckConstraint("ck_settings_min_lead_days", "min_lead_days BETWEEN 0 AND 120");
            t.HasCheckConstraint("ck_settings_default_supplier_lead_days", "default_supplier_lead_days BETWEEN 0 AND 365");
            t.HasCheckConstraint("ck_settings_daily_tasks_hour", "daily_tasks_hour BETWEEN 0 AND 23");
            t.HasCheckConstraint("ck_settings_customer_message_lang", "customer_message_lang IN ('ar','en')");
            t.HasCheckConstraint("ck_settings_min_margin_percent", "min_margin_percent BETWEEN 0 AND 90");
            t.HasCheckConstraint("ck_settings_margin_lookback_days", "margin_lookback_days BETWEEN 1 AND 365");
            t.HasCheckConstraint("ck_settings_quote_valid_days", "quote_valid_days BETWEEN 1 AND 90");
            t.HasCheckConstraint("ck_settings_quote_followup_days", "quote_followup_days BETWEEN 1 AND 30");
            t.HasCheckConstraint("ck_settings_quote_expiring_days", "quote_expiring_days BETWEEN 0 AND 14");
            t.HasCheckConstraint("ck_settings_quote_reminder_max", "quote_reminder_max BETWEEN 0 AND 5");
            t.HasCheckConstraint("ck_settings_warranty_default_months", "warranty_default_months BETWEEN 0 AND 120");
            t.HasCheckConstraint("ck_settings_maintenance_interval_months", "maintenance_interval_months BETWEEN 0 AND 60");
            t.HasCheckConstraint("ck_settings_review_request_delay_days", "review_request_delay_days BETWEEN 0 AND 14");
            t.HasCheckConstraint("ck_settings_review_link_valid_days", "review_link_valid_days BETWEEN 7 AND 180");
            t.HasCheckConstraint("ck_settings_google_review_url", "google_review_url IS NULL OR (google_review_url LIKE 'https://%' AND char_length(google_review_url) <= 300)");
            t.HasCheckConstraint("ck_settings_commission_delivery_per_job", "commission_delivery_per_job BETWEEN 0 AND 999.999");
            t.HasCheckConstraint("ck_settings_commission_installation_per_job", "commission_installation_per_job BETWEEN 0 AND 999.999");
            t.HasCheckConstraint("ck_settings_public_photo_limit", "public_photo_limit BETWEEN 0 AND 10");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.ContactPhone).HasMaxLength(30);
        builder.Property(s => s.ContactWhatsapp).HasMaxLength(15);
        builder.Property(s => s.ContactEmail).HasMaxLength(254);
        builder.Property(s => s.CompanyNameAr).HasMaxLength(CompanyInfo.NameMaxLength).HasDefaultValue(CompanyInfo.Defaults.NameAr);
        builder.Property(s => s.CompanyNameEn).HasMaxLength(CompanyInfo.NameMaxLength).HasDefaultValue(CompanyInfo.Defaults.NameEn);
        builder.Property(s => s.CompanyAddressAr).HasMaxLength(CompanyInfo.AddressMaxLength).HasDefaultValue(CompanyInfo.Defaults.AddressAr);
        builder.Property(s => s.CompanyAddressEn).HasMaxLength(CompanyInfo.AddressMaxLength).HasDefaultValue(CompanyInfo.Defaults.AddressEn);
        builder.Property(s => s.CompanyCrNo).HasMaxLength(CompanyInfo.CrNoMaxLength);
        builder.Property(s => s.DocumentNoteAr).HasMaxLength(CompanyInfo.NoteMaxLength);
        builder.Property(s => s.DocumentNoteEn).HasMaxLength(CompanyInfo.NoteMaxLength);
        builder.Property(s => s.HoursPerDay).HasPrecision(4, 1);
        builder.Property(s => s.EfficiencyPct).HasPrecision(5, 2).HasDefaultValue(100m);
        builder.Property(s => s.WaitHours).HasPrecision(6, 2).HasDefaultValue(0m);
        builder.Property(s => s.ReworkPct).HasPrecision(5, 2).HasDefaultValue(0m);
        builder.Property(s => s.SetupMinutesPerOrder).HasDefaultValue(0);
        builder.Property(s => s.DeliveryDays).HasDefaultValue(1);
        builder.Property(s => s.BigOrderDoors).HasDefaultValue(30);
        builder.Property(s => s.BigOrderDeliveryDays).HasDefaultValue(2);
        builder.Property(s => s.MinLeadDays).HasDefaultValue(0);
        builder.Property(s => s.DefaultSupplierLeadDays).HasDefaultValue(5);
        builder.Property(s => s.WorkingDays).HasColumnType("smallint[]");
        builder.Property(s => s.DailyTasksHour).HasDefaultValue((short)7);
        builder.Property(s => s.DigestEnabled).HasDefaultValue(true);
        builder.Property(s => s.DigestEmail).HasDefaultValue(false);
        builder.Property(s => s.CustomerMessageLang).HasMaxLength(2).HasDefaultValue("ar");
        builder.Property(s => s.MinMarginPercent).HasPrecision(5, 2).HasDefaultValue(25m);
        builder.Property(s => s.MarginLookbackDays).HasDefaultValue((short)30);
        builder.Property(s => s.CostFromReceipt).HasDefaultValue(true);
        builder.Property(s => s.QuoteValidDays).HasDefaultValue((short)14);
        builder.Property(s => s.QuoteFollowupDays).HasDefaultValue((short)2);
        builder.Property(s => s.QuoteExpiringDays).HasDefaultValue((short)3);
        builder.Property(s => s.QuoteReminderMax).HasDefaultValue((short)2);
        builder.Property(s => s.WarrantyDefaultMonths).HasDefaultValue((short)12);
        builder.Property(s => s.MaintenanceIntervalMonths).HasDefaultValue((short)12);
        builder.Property(s => s.ReviewRequestsEnabled).HasDefaultValue(true);
        builder.Property(s => s.ReviewRequestDelayDays).HasDefaultValue((short)1);
        builder.Property(s => s.ReviewLinkValidDays).HasDefaultValue((short)60);
        builder.Property(s => s.GoogleReviewUrl).HasMaxLength(ReviewSettings.MaxUrlLength);
        builder.Property(s => s.CommissionDeliveryPerJob).HasPrecision(10, 3).HasDefaultValue(0m);
        builder.Property(s => s.CommissionInstallationPerJob).HasPrecision(10, 3).HasDefaultValue(0m);
        builder.Property(s => s.TrackingMsgCreated).HasDefaultValue(true);
        builder.Property(s => s.TrackingMsgReady).HasDefaultValue(true);
        builder.Property(s => s.TrackingMsgScheduled).HasDefaultValue(true);
        builder.Property(s => s.TrackingMsgInstalled).HasDefaultValue(true);
        builder.Property(s => s.TrackingMsgProduction).HasDefaultValue(true);
        builder.Property(s => s.TrackingMsgQuality).HasDefaultValue(true);
        builder.Property(s => s.TrackingMsgDelivered).HasDefaultValue(true);
        builder.Property(s => s.TrackingShowBalance).HasDefaultValue(true);
        builder.Property(s => s.RequireDeliverySignature).HasDefaultValue(false);
        builder.Property(s => s.RequireInstallationSignature).HasDefaultValue(false);
        builder.Property(s => s.PublicPhotoLimit).HasDefaultValue((short)5);

        // A small value that is always read whole, never queried inside: a json array of {w, h}.
        builder.Property(s => s.Presets)
            .HasColumnType("jsonb")
            .HasConversion(
                presets => JsonSerializer.Serialize(presets, Json),
                text => (IReadOnlyList<SizePreset>)JsonSerializer.Deserialize<List<SizePreset>>(text, Json)!,
                new ValueComparer<IReadOnlyList<SizePreset>>(
                    (a, b) => a != null && b != null && a.SequenceEqual(b),
                    v => v.Aggregate(0, (hash, p) => HashCode.Combine(hash, p)),
                    v => v.ToList()));
    }
}
