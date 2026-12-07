using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Inventory;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Inventory;

internal sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
    {
        var statuses = string.Join(",", KebabCaseEnumConverter<PurchaseOrderStatus>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("purchase_orders", Schemas.Inventory, t =>
        {
            t.HasCheckConstraint("ck_purchase_orders_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_purchase_orders_dates", "expected_date >= po_date");
            t.HasCheckConstraint("ck_purchase_orders_total", "total >= 0");

            // R15: only a draft may have no supplier.
            t.HasCheckConstraint("ck_purchase_orders_supplier", "status = 'draft' OR char_length(btrim(supplier)) > 0");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.No).HasColumnName("no").HasMaxLength(16);
        builder.Property(p => p.Supplier).HasMaxLength(PurchaseOrder.SupplierMaxLength).HasDefaultValue(string.Empty);
        builder.Property(p => p.PoDate).HasColumnType("date");
        builder.Property(p => p.ExpectedDate).HasColumnType("date");
        builder.Property(p => p.Status).HasConversion<KebabCaseEnumConverter<PurchaseOrderStatus>>().HasMaxLength(10);
        builder.Property(p => p.Notes).HasMaxLength(PurchaseOrder.NotesMaxLength);
        builder.Property(p => p.Total).HasPrecision(12, 3);

        builder.HasMany(p => p.Lines).WithOne().HasForeignKey(l => l.PoId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(p => p.No).IsUnique().HasDatabaseName("ux_purchase_orders_no");

        // The open orders: the quantity on order of the suggestions and the value of the open orders.
        builder.HasIndex(p => p.Status).HasFilter("status IN ('draft','sent')").HasDatabaseName("ix_purchase_orders_open");

        // The list, newest first.
        builder.HasIndex(p => new { p.PoDate, p.No }).IsDescending(true, true).HasDatabaseName("ix_purchase_orders_date");
    }
}
