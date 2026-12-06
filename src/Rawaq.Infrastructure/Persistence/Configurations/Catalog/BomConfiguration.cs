using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Catalog;

namespace Rawaq.Infrastructure.Persistence.Configurations.Catalog;

internal sealed class BomConfiguration : IEntityTypeConfiguration<Bom>
{
    public void Configure(EntityTypeBuilder<Bom> builder)
    {
        builder.ToTable("boms", Schemas.Catalog, t =>
            t.HasCheckConstraint("ck_boms_minutes", "cutting_min >= 0 AND assembly_min >= 0 AND finishing_min >= 0 AND packing_min >= 0"));

        // 1:1 with the product: the product id is the key (and the foreign key).
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).HasColumnName("product_id");
        builder.Ignore(b => b.ProductId);
        builder.Ignore(b => b.ProcessMinutes);
        builder.Property(b => b.CuttingMin).HasPrecision(7, 2);
        builder.Property(b => b.AssemblyMin).HasPrecision(7, 2);
        builder.Property(b => b.FinishingMin).HasPrecision(7, 2);
        builder.Property(b => b.PackingMin).HasPrecision(7, 2);

        builder.HasOne<Product>().WithOne().HasForeignKey<Bom>(b => b.Id).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(b => b.Lines).WithOne().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(b => b.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
