using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class InspectionResultConfiguration : IEntityTypeConfiguration<InspectionResult>
{
    public const string ItemKind = "ItemKind";

    public void Configure(EntityTypeBuilder<InspectionResult> builder)
    {
        builder.ToTable("inspection_results", Schemas.Operations, t =>
        {
            t.HasCheckConstraint("ck_inspection_results_item_kind", $"item_kind = '{LookupKinds.CheckItem}'");
            t.HasCheckConstraint("ck_inspection_results_note", $"note IS NULL OR char_length(note) <= {Inspection.ResultNoteMaxLength}");
        });

        // One result per check item in an inspection (R9).
        builder.HasKey(r => new { r.InspectionId, r.ItemCode });
        builder.Property(r => r.ItemCode).HasMaxLength(LookupCode.MaxLength);
        builder.Property(r => r.Note).HasMaxLength(Inspection.ResultNoteMaxLength);
        builder.Property(r => r.Position).HasColumnType("smallint");

        // The pinned lookup pair (spec 02): item_kind is always check-item, and (item_kind, item_code) is a composite foreign key to the lookups.
        builder.Property<string>(ItemKind).IsRequired().HasMaxLength(20).HasDefaultValue(LookupKinds.CheckItem);
        builder.HasOne<Lookup>().WithMany().HasForeignKey(ItemKind, nameof(InspectionResult.ItemCode))
            .HasPrincipalKey(nameof(Lookup.Kind), nameof(Lookup.Code)).OnDelete(DeleteBehavior.Restrict);

        // The check item usage counter and the RESTRICT check before a check item is deleted (spec 02 R6).
        builder.HasIndex(ItemKind, nameof(InspectionResult.ItemCode)).HasDatabaseName("ix_inspection_results_item");

        // The defect Pareto (part 09) reads only the failed checks: the condition inside the index keeps it small.
        builder.HasIndex(r => r.ItemCode).HasFilter("NOT pass").HasDatabaseName("ix_inspection_results_failed");
    }
}
