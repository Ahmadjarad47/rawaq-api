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
            t.HasCheckConstraint("ck_settings_contact_phone", "char_length(contact_phone) BETWEEN 5 AND 30");
            t.HasCheckConstraint("ck_settings_contact_whatsapp", "contact_whatsapp ~ '^[0-9]{8,15}$'");
            t.HasCheckConstraint("ck_settings_working_days", "cardinality(working_days) BETWEEN 1 AND 7 AND working_days <@ ARRAY[0,1,2,3,4,5,6]::smallint[]");
            t.HasCheckConstraint("ck_settings_hours_per_day", "hours_per_day BETWEEN 1 AND 24");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.ContactPhone).HasMaxLength(30);
        builder.Property(s => s.ContactWhatsapp).HasMaxLength(15);
        builder.Property(s => s.ContactEmail).HasMaxLength(254);
        builder.Property(s => s.HoursPerDay).HasPrecision(4, 1);
        builder.Property(s => s.WorkingDays).HasColumnType("smallint[]");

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
