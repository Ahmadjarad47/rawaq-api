using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Catalog;

namespace Rawaq.Infrastructure.Persistence.Configurations.Catalog;

internal sealed class CostProfileConfiguration : IEntityTypeConfiguration<CostProfile>
{
    public void Configure(EntityTypeBuilder<CostProfile> builder)
    {
        builder.ToTable("cost_profiles", Schemas.Catalog, t =>
        {
            t.HasCheckConstraint("ck_cost_profiles_costs", "material_cost >= 0 AND labor_cost >= 0");
            t.HasCheckConstraint("ck_cost_profiles_overhead", "overhead_pct BETWEEN 0 AND 500");
        });

        // 1:1 with the product: the product id is the key (and the foreign key).
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("product_id");
        builder.Ignore(c => c.ProductId);
        builder.Ignore(c => c.UnitCost);
        builder.Property(c => c.MaterialCost).HasPrecision(12, 3);
        builder.Property(c => c.LaborCost).HasPrecision(12, 3);
        builder.Property(c => c.OverheadPct).HasPrecision(6, 2);

        builder.HasOne<Product>().WithOne().HasForeignKey<CostProfile>(c => c.Id).OnDelete(DeleteBehavior.Cascade);
    }
}
