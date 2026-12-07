using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Sales;

namespace Rawaq.Infrastructure.Persistence.Configurations.Sales;

internal sealed class QuoteLineAccessoryConfiguration : IEntityTypeConfiguration<QuoteLineAccessory>
{
    public void Configure(EntityTypeBuilder<QuoteLineAccessory> builder)
    {
        builder.ToTable("quote_line_accessories", Schemas.Sales, t => t.HasCheckConstraint("ck_quote_line_accessories_price", "price >= 0"));

        builder.HasKey(a => new { a.QuoteLineId, a.Code });
        builder.Property(a => a.Code).HasMaxLength(40);
        builder.Property(a => a.Name).HasMaxLength(80);
        builder.Property(a => a.NameEn).HasMaxLength(80);
        builder.Property(a => a.Price).HasPrecision(12, 3);
    }
}
