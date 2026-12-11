using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Inventory;

namespace Rawaq.Infrastructure.Persistence.Configurations.Inventory;

internal sealed class MarginAlertMarkConfiguration : IEntityTypeConfiguration<MarginAlertMark>
{
    public void Configure(EntityTypeBuilder<MarginAlertMark> builder)
    {
        builder.ToTable("margin_alert_marks", Schemas.Inventory, t => t.HasCheckConstraint("ck_margin_alert_marks_kind", "kind IN ('quote','order')"));

        builder.HasKey(m => new { m.Kind, m.LineId });
        builder.Property(m => m.Kind).HasMaxLength(8);
    }
}
