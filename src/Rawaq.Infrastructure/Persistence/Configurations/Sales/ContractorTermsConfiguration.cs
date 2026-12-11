using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Sales;

namespace Rawaq.Infrastructure.Persistence.Configurations.Sales;

internal sealed class ContractorTermsConfiguration : IEntityTypeConfiguration<ContractorTerms>
{
    public void Configure(EntityTypeBuilder<ContractorTerms> builder)
    {
        builder.ToTable("contractor_terms", Schemas.Sales, t =>
        {
            t.HasCheckConstraint("ck_contractor_terms_discount", "discount_percent BETWEEN 0 AND 50");
            t.HasCheckConstraint("ck_contractor_terms_retention", "default_retention_percent BETWEEN 0 AND 20");
            t.HasCheckConstraint("ck_contractor_terms_days", "payment_terms_days BETWEEN 0 AND 180");
            t.HasCheckConstraint("ck_contractor_terms_notes", $"char_length(notes) <= {ContractorTerms.NotesMaxLength}");
        });

        // The key is the customer (one row per customer).
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("customer_id").ValueGeneratedNever();
        builder.Ignore(t => t.CustomerId);
        builder.Property(t => t.DiscountPercent).HasPrecision(5, 2).HasDefaultValue(0m);
        builder.Property(t => t.DefaultRetentionPercent).HasPrecision(5, 2).HasDefaultValue(0m);
        builder.Property(t => t.PaymentTermsDays).HasColumnType("smallint").HasDefaultValue(0);
        builder.Property(t => t.Notes).HasMaxLength(ContractorTerms.NotesMaxLength);

        builder.HasOne<Customer>().WithOne().HasForeignKey<ContractorTerms>(t => t.Id).OnDelete(DeleteBehavior.Cascade);
    }
}
