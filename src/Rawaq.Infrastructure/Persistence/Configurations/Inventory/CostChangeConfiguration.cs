using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Inventory;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Inventory;

internal sealed class CostChangeConfiguration : IEntityTypeConfiguration<CostChange>
{
    public void Configure(EntityTypeBuilder<CostChange> builder)
    {
        var sources = string.Join(",", KebabCaseEnumConverter<CostChangeSource>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("cost_changes", Schemas.Inventory, t =>
        {
            t.HasCheckConstraint("ck_cost_changes_old_cost", "old_cost >= 0");
            t.HasCheckConstraint("ck_cost_changes_new_cost", "new_cost >= 0");
            t.HasCheckConstraint("ck_cost_changes_changed", "new_cost <> old_cost");
            t.HasCheckConstraint("ck_cost_changes_source", $"source IN ({sources})");
        });

        builder.HasKey(c => c.Id);
        builder.Ignore(c => c.ChangePct);
        builder.Property(c => c.OldCost).HasPrecision(12, 3);
        builder.Property(c => c.NewCost).HasPrecision(12, 3);
        builder.Property(c => c.Source).HasConversion<KebabCaseEnumConverter<CostChangeSource>>().HasMaxLength(16);
        builder.Property(c => c.SourceRef).HasMaxLength(CostChange.SourceRefMaxLength);

        // The history is deleted with the item (the item delete is already refused while anything uses it).
        builder.HasOne<StockItem>().WithMany().HasForeignKey(c => c.StockItemId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => new { c.StockItemId, c.ChangedAt }).IsDescending(false, true).HasDatabaseName("ix_cost_changes_item_at");
        builder.HasIndex(c => c.ChangedAt).IsDescending().HasDatabaseName("ix_cost_changes_at");
    }
}
