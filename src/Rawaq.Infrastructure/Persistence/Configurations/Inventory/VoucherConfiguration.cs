using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Inventory;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Inventory;

internal sealed class VoucherConfiguration : IEntityTypeConfiguration<Voucher>
{
    public void Configure(EntityTypeBuilder<Voucher> builder)
    {
        var statuses = string.Join(",", KebabCaseEnumConverter<VoucherStatus>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("vouchers", Schemas.Inventory, t =>
        {
            t.HasCheckConstraint("ck_vouchers_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_vouchers_issued", "status <> 'issued' OR issued_at IS NOT NULL");
            t.HasCheckConstraint("ck_vouchers_cancelled", "status <> 'cancelled' OR cancelled_at IS NOT NULL");
        });

        builder.HasKey(v => v.Id);
        builder.Property(v => v.No).HasColumnName("no").HasMaxLength(16);
        builder.Property(v => v.VoucherDate).HasColumnType("date");
        builder.Property(v => v.Status).HasConversion<KebabCaseEnumConverter<VoucherStatus>>().HasMaxLength(10);
        builder.Property(v => v.Note).HasMaxLength(Voucher.NoteMaxLength);
        builder.Property(v => v.IssuedBy).HasMaxLength(Voucher.IssuedByMaxLength);

        builder.HasOne<Order>().WithMany().HasForeignKey(v => v.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(v => v.Lines).WithOne().HasForeignKey(l => l.VoucherId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(v => v.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(v => v.No).IsUnique().HasDatabaseName("ux_vouchers_no");

        // The status tabs of the list, newest first.
        builder.HasIndex(v => new { v.Status, v.VoucherDate }).IsDescending(false, true).HasDatabaseName("ix_vouchers_status_date");

        // The vouchers of an order and the RESTRICT check on deleting the order.
        builder.HasIndex(v => v.OrderId).HasFilter("order_id IS NOT NULL").HasDatabaseName("ix_vouchers_order");
    }
}
