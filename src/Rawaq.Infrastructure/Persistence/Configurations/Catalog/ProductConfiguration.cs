using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.MasterData;

namespace Rawaq.Infrastructure.Persistence.Configurations.Catalog;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", Schemas.Catalog, t =>
        {
            t.HasCheckConstraint("ck_products_slug", $"slug ~ '{ProductSlug.Pattern}' AND char_length(slug) <= {ProductSlug.MaxLength}");
            t.HasCheckConstraint("ck_products_names", $"char_length(name) BETWEEN 1 AND {Product.NameMaxLength} AND char_length(name_en) BETWEEN 1 AND {Product.NameMaxLength}");
            t.HasCheckConstraint("ck_products_width", $"width BETWEEN {Product.MinWidth} AND {Product.MaxWidth}");
            t.HasCheckConstraint("ck_products_height", $"height BETWEEN {Product.MinHeight} AND {Product.MaxHeight}");
            t.HasCheckConstraint("ck_products_price", "price > 0");
            t.HasCheckConstraint("ck_products_description", $"description IS NULL OR char_length(description) <= {Product.DescriptionMaxLength}");
            t.HasPinnedKindCheck("products", "type", LookupKinds.DoorType);
            t.HasPinnedKindCheck("products", "family", LookupKinds.DoorFamily);
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Slug).HasMaxLength(ProductSlug.MaxLength);
        builder.Property(p => p.Type).HasMaxLength(LookupCode.MaxLength);
        builder.Property(p => p.Family).HasMaxLength(LookupCode.MaxLength);
        builder.Property(p => p.Name).HasMaxLength(Product.NameMaxLength);
        builder.Property(p => p.NameEn).HasMaxLength(Product.NameMaxLength);
        builder.Property(p => p.Price).HasPrecision(12, 3);
        builder.Property(p => p.Description).HasMaxLength(Product.DescriptionMaxLength);

        builder.HasPinnedLookup(nameof(Product.Type), LookupKinds.DoorType);
        builder.HasPinnedLookup(nameof(Product.Family), LookupKinds.DoorFamily);

        // The public URL /doors/{slug}, and the public list (active products, by family).
        builder.HasIndex(p => p.Slug).IsUnique();
        builder.HasIndex(p => new { p.Active, p.Family });

        builder.HasMany(p => p.Colors).WithOne().HasForeignKey(c => c.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Colors).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(p => p.ColorCodes);
    }
}
