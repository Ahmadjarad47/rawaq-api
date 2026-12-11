using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Infrastructure.Persistence.Configurations.Sales;

internal sealed class ContractorPriceConfiguration : IEntityTypeConfiguration<ContractorPrice>
{
    public void Configure(EntityTypeBuilder<ContractorPrice> builder)
    {
        builder.ToTable("contractor_prices", Schemas.Sales, t =>
            t.HasCheckConstraint("ck_contractor_prices_price", $"unit_price > 0 AND unit_price <= {ContractorPrice.MaxUnitPrice.ToString(System.Globalization.CultureInfo.InvariantCulture)}"));

        builder.HasKey(p => new { p.CustomerId, p.ProductId });
        builder.Property(p => p.UnitPrice).HasPrecision(12, 3);

        builder.HasOne<Customer>().WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Product>().WithMany().HasForeignKey(p => p.ProductId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => p.ProductId);
    }
}
