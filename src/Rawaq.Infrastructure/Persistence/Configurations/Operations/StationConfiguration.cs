using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Operations;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class StationConfiguration : IEntityTypeConfiguration<Station>
{
    public void Configure(EntityTypeBuilder<Station> builder)
    {
        var kinds = string.Join(",", KebabCaseEnumConverter<StationKind>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("stations", Schemas.Operations, t =>
        {
            t.HasCheckConstraint("ck_stations_name", $"char_length(name) BETWEEN 1 AND {Station.NameMaxLength}");
            t.HasCheckConstraint("ck_stations_name_en", $"name_en IS NULL OR char_length(name_en) <= {Station.NameMaxLength}");
            t.HasCheckConstraint("ck_stations_kind", $"kind IN ({kinds})");
            t.HasCheckConstraint("ck_stations_doors_per_day", $"doors_per_day BETWEEN {Station.MinDoorsPerDay} AND {Station.MaxDoorsPerDay}");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(Station.NameMaxLength);
        builder.Property(s => s.NameEn).HasMaxLength(Station.NameMaxLength);
        builder.Property(s => s.Kind).HasConversion<KebabCaseEnumConverter<StationKind>>().HasMaxLength(10);
        builder.Property(s => s.DoorsPerDay).HasColumnType("integer");
        builder.Property(s => s.Active).HasDefaultValue(true);
        builder.Property(s => s.SortOrder).HasColumnType("smallint");

        // The capacity (the slowest active station) and the capacity of each kind read the active rows only.
        builder.HasIndex(s => s.Kind).HasFilter("active").HasDatabaseName("ix_stations_active");
    }
}
