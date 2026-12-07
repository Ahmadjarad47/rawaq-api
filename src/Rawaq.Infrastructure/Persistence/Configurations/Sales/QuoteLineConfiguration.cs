using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Sales;

namespace Rawaq.Infrastructure.Persistence.Configurations.Sales;

/// <summary>The snapshot of a quote line: no foreign keys to the product or the lookups, so the catalog can change freely (R17).</summary>
internal sealed class QuoteLineConfiguration : IEntityTypeConfiguration<QuoteLine>
{
    public void Configure(EntityTypeBuilder<QuoteLine> builder)
    {
        builder.ToTable("quote_lines", Schemas.Sales, t =>
        {
            t.HasCheckConstraint("ck_quote_lines_qty", $"qty BETWEEN {Quote.MinQty} AND {Quote.MaxQty}");
            t.HasCheckConstraint("ck_quote_lines_prices", "unit_price >= 0 AND accessories_per_door >= 0 AND line_total >= 0");
        });

        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.LineNo).HasColumnType("smallint");
        builder.Property(l => l.ProductName).HasMaxLength(120);
        builder.Property(l => l.ProductNameEn).HasMaxLength(120);
        builder.Property(l => l.DoorType).HasMaxLength(40);
        builder.Property(l => l.Family).HasMaxLength(40);
        builder.Property(l => l.Color).HasMaxLength(40);
        builder.Property(l => l.Width).HasColumnType("smallint");
        builder.Property(l => l.Height).HasColumnType("smallint");
        builder.Property(l => l.UnitPrice).HasPrecision(12, 3);
        builder.Property(l => l.AccessoriesPerDoor).HasPrecision(12, 3);
        builder.Property(l => l.LineTotal).HasPrecision(12, 3);

        builder.HasMany(l => l.Accessories).WithOne().HasForeignKey(a => a.QuoteLineId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(l => l.Accessories).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(l => new { l.QuoteId, l.LineNo }).IsUnique();
    }
}
