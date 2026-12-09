using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Sales;

internal sealed class OrderPaymentConfiguration : IEntityTypeConfiguration<OrderPayment>
{
    public void Configure(EntityTypeBuilder<OrderPayment> builder)
    {
        var methods = string.Join(",", KebabCaseEnumConverter<PaymentMethod>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("order_payments", Schemas.Sales, t =>
        {
            t.HasCheckConstraint("ck_order_payments_amount", "amount > 0");
            t.HasCheckConstraint("ck_order_payments_method", $"method IN ({methods})");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.ReceiptNo).HasMaxLength(24);
        builder.Property(p => p.Amount).HasPrecision(12, 3);
        builder.Property(p => p.PaidOn).HasColumnType("date");
        builder.Property(p => p.Method).HasConversion<KebabCaseEnumConverter<PaymentMethod>>().HasMaxLength(12);
        builder.Property(p => p.Note).HasMaxLength(OrderPayment.NoteMaxLength);

        builder.HasIndex(p => new { p.OrderId, p.PaidOn });
        builder.HasIndex(p => p.PaidOn);
        builder.HasIndex(p => p.ReceiptNo).IsUnique();
    }
}
