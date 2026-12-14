using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence.Auditing;

namespace Rawaq.Infrastructure.Persistence.Configurations.Aftersales;

internal sealed class DoorUnitConfiguration : IEntityTypeConfiguration<DoorUnit>
{
    public void Configure(EntityTypeBuilder<DoorUnit> builder)
    {
        builder.ToTable("door_units", Schemas.Aftersales, t =>
        {
            t.HasCheckConstraint("ck_door_units_public_token", "public_token ~ '^[0-9a-f]{32}$'");
            t.HasCheckConstraint("ck_door_units_warranty_months", $"warranty_months BETWEEN {DoorUnit.MinWarrantyMonths} AND {DoorUnit.MaxWarrantyMonths}");
            t.HasCheckConstraint("ck_door_units_line_unit", "line_no >= 1 AND unit_no >= 1");
            t.HasCheckConstraint("ck_door_units_maintenance_cycles", "maintenance_cycles >= 0");
            // R22: an inactive door has a reason and a day; an active one has neither.
            t.HasCheckConstraint("ck_door_units_inactive", "(active AND inactive_reason IS NULL AND inactive_since IS NULL) OR (NOT active AND inactive_reason IS NOT NULL AND inactive_since IS NOT NULL)");
        });

        builder.HasKey(u => u.Id);
        builder.Property(u => u.LineNo).HasColumnType("smallint");
        builder.Property(u => u.UnitNo).HasColumnType("smallint");
        builder.Property(u => u.Code).HasMaxLength(60);
        builder.Property(u => u.PublicToken).HasMaxLength(32).ExcludeFromAudit();
        builder.Property(u => u.ProductNameAr).HasMaxLength(Product.NameMaxLength);
        builder.Property(u => u.ProductNameEn).HasMaxLength(Product.NameMaxLength);
        builder.Property(u => u.Family).HasMaxLength(40);
        builder.Property(u => u.Color).HasMaxLength(40);
        builder.Property(u => u.Width).HasColumnType("smallint");
        builder.Property(u => u.Height).HasColumnType("smallint");
        builder.Property(u => u.InstalledOn).HasColumnType("date");
        builder.Property(u => u.WarrantyMonths).HasColumnType("smallint");
        builder.Property(u => u.WarrantyEndsOn).HasColumnType("date");
        builder.Property(u => u.NextMaintenanceOn).HasColumnType("date");
        builder.Property(u => u.MaintenanceCycles).HasColumnType("smallint").HasDefaultValue((short)0);
        builder.Property(u => u.Active).HasDefaultValue(true);
        builder.Property(u => u.InactiveReason).HasMaxLength(DoorUnit.InactiveReasonMaxLength);

        builder.HasOne<Order>().WithMany().HasForeignKey(u => u.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Product>().WithMany().HasForeignKey(u => u.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Team>().WithMany().HasForeignKey(u => u.InstalledByTeamId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(u => u.Code).IsUnique().HasDatabaseName("ux_door_units_code");
        builder.HasIndex(u => u.PublicToken).IsUnique().HasDatabaseName("ux_door_units_public_token");
        builder.HasIndex(u => new { u.OrderId, u.LineNo, u.UnitNo }).IsUnique().HasDatabaseName("ux_door_units_order_line_unit");

        // The order page and the RESTRICT check before an order is deleted; the daily reminder; the product delete check; the team stats of part 24.
        builder.HasIndex(u => u.OrderId).HasDatabaseName("ix_door_units_order");
        builder.HasIndex(u => u.NextMaintenanceOn).HasFilter("active AND next_maintenance_on IS NOT NULL").HasDatabaseName("ix_door_units_next_maintenance");
        builder.HasIndex(u => u.ProductId).HasDatabaseName("ix_door_units_product");
        builder.HasIndex(u => new { u.InstalledByTeamId, u.InstalledOn }).HasDatabaseName("ix_door_units_team_installed");
    }
}
