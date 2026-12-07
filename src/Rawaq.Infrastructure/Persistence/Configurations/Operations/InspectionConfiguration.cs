using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class InspectionConfiguration : IEntityTypeConfiguration<Inspection>
{
    public void Configure(EntityTypeBuilder<Inspection> builder)
    {
        var outcomes = string.Join(",", KebabCaseEnumConverter<InspectionOutcome>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("inspections", Schemas.Operations, t =>
        {
            t.HasCheckConstraint("ck_inspections_outcome", $"outcome IN ({outcomes})");
            t.HasCheckConstraint("ck_inspections_inspector", $"char_length(inspector) BETWEEN 1 AND {Inspection.InspectorMaxLength}");
            t.HasCheckConstraint("ck_inspections_defects_count", "defects_count >= 0");
            t.HasCheckConstraint("ck_inspections_stages", $"stage_before BETWEEN 0 AND {OrderStages.Count - 1} AND stage_after BETWEEN 0 AND {OrderStages.Count - 1}");
            t.HasCheckConstraint("ck_inspections_notes", $"notes IS NULL OR char_length(notes) <= {Inspection.NotesMaxLength}");
        });

        builder.HasKey(i => i.Id);
        builder.Property(i => i.InspectionDate).HasColumnType("date");
        builder.Property(i => i.Inspector).HasMaxLength(Inspection.InspectorMaxLength);
        builder.Property(i => i.Outcome).HasConversion<KebabCaseEnumConverter<InspectionOutcome>>().HasMaxLength(6);
        builder.Property(i => i.DefectsCount).HasColumnType("smallint");
        builder.Property(i => i.StageBefore).HasColumnType("smallint");
        builder.Property(i => i.StageAfter).HasColumnType("smallint");
        builder.Property(i => i.Notes).HasMaxLength(Inspection.NotesMaxLength);

        builder.HasOne<Order>().WithMany().HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(i => i.Results).WithOne().HasForeignKey(r => r.InspectionId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(i => i.Results).UsePropertyAccessMode(PropertyAccessMode.Field);

        // The inspections of one order, the reject count of an order and the first inspection of each order (DISTINCT ON, part 09); also the foreign key index.
        builder.HasIndex(i => new { i.OrderId, i.InspectionDate, i.Id }).HasDatabaseName("ix_inspections_order_date");

        // The history newest first by keyset and the period filter.
        builder.HasIndex(i => new { i.InspectionDate, i.Id }).IsDescending(true, true).HasDatabaseName("ix_inspections_date");
    }
}
