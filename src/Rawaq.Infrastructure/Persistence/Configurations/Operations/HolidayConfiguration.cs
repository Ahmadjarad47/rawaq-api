using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class HolidayConfiguration : IEntityTypeConfiguration<Holiday>
{
    public void Configure(EntityTypeBuilder<Holiday> builder)
    {
        builder.ToTable("holidays", Schemas.Operations, t =>
        {
            t.HasCheckConstraint("ck_holidays_name", $"char_length(name) BETWEEN 1 AND {Holiday.NameMaxLength}");
            t.HasCheckConstraint("ck_holidays_name_en", $"name_en IS NULL OR char_length(name_en) <= {Holiday.NameMaxLength}");
        });

        builder.HasKey(h => h.Id);
        builder.Property(h => h.Name).HasMaxLength(Holiday.NameMaxLength);
        builder.Property(h => h.NameEn).HasMaxLength(Holiday.NameMaxLength);

        // R12: one holiday a day; the calendar reads a range of days.
        builder.HasIndex(h => h.Day).IsUnique().HasDatabaseName("ux_holidays_day");
    }
}
