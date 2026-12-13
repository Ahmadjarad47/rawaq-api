using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Sales;

namespace Rawaq.Infrastructure.Persistence.Configurations.Sales;

internal sealed class OrderStageEventConfiguration : IEntityTypeConfiguration<OrderStageEvent>
{
    public void Configure(EntityTypeBuilder<OrderStageEvent> builder)
    {
        builder.ToTable("order_stage_events", Schemas.Sales, t =>
        {
            t.HasCheckConstraint("ck_order_stage_events_stages", $"from_stage BETWEEN 0 AND {OrderStages.Count - 1} AND to_stage BETWEEN 0 AND {OrderStages.Count - 1} AND from_stage <> to_stage");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.FromStage).HasColumnType("smallint");
        builder.Property(e => e.ToStage).HasColumnType("smallint");

        // The history goes with its order (part 27 R20); the timeline reads one order's changes in time order.
        builder.HasOne<Order>().WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => new { e.OrderId, e.At }).HasDatabaseName("ix_order_stage_events_order_at");
    }
}
