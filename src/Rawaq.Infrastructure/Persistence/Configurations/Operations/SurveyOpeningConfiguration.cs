using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Catalog;
using Rawaq.Domain.Operations;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class SurveyOpeningConfiguration : IEntityTypeConfiguration<SurveyOpening>
{
    public void Configure(EntityTypeBuilder<SurveyOpening> builder)
    {
        var directions = string.Join(",", KebabCaseEnumConverter<OpeningDirection>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("survey_openings", Schemas.Operations, t =>
        {
            t.HasCheckConstraint("ck_survey_openings_position", $"position BETWEEN 1 AND {Survey.MaxOpenings}");
            t.HasCheckConstraint("ck_survey_openings_label", $"char_length(label) BETWEEN 1 AND {SurveyOpening.LabelMaxLength}");
            t.HasCheckConstraint("ck_survey_openings_width", $"width BETWEEN {SurveyOpening.MinSize} AND {SurveyOpening.MaxSize}");
            t.HasCheckConstraint("ck_survey_openings_height", $"height BETWEEN {SurveyOpening.MinSize} AND {SurveyOpening.MaxSize}");
            t.HasCheckConstraint("ck_survey_openings_wall_depth", $"wall_depth IS NULL OR wall_depth BETWEEN {SurveyOpening.MinWallDepth} AND {SurveyOpening.MaxWallDepth}");
            t.HasCheckConstraint("ck_survey_openings_direction", $"direction IN ({directions})");
            t.HasCheckConstraint("ck_survey_openings_qty", $"qty BETWEEN {SurveyOpening.MinQty} AND {SurveyOpening.MaxQty}");
            t.HasCheckConstraint("ck_survey_openings_notes", $"notes IS NULL OR char_length(notes) <= {SurveyOpening.NotesMaxLength}");
        });

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Position).HasColumnType("smallint");
        builder.Property(o => o.Label).HasMaxLength(SurveyOpening.LabelMaxLength);
        builder.Property(o => o.Width).HasColumnType("smallint");
        builder.Property(o => o.Height).HasColumnType("smallint");
        builder.Property(o => o.WallDepth).HasColumnType("smallint");
        builder.Property(o => o.Direction).HasConversion<KebabCaseEnumConverter<OpeningDirection>>().HasMaxLength(10);
        builder.Property(o => o.Color).HasMaxLength(SurveyOpening.ColorMaxLength);
        builder.Property(o => o.AccessoryCodes).HasColumnType("text[]");
        builder.Property(o => o.Qty).HasColumnType("smallint");
        builder.Property(o => o.Notes).HasMaxLength(SurveyOpening.NotesMaxLength);

        // The product the opening suggests: a product that a survey uses cannot be deleted (S21.19).
        builder.HasOne<Product>().WithMany().HasForeignKey(o => o.ProductId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(o => new { o.SurveyId, o.Position }).HasDatabaseName("ix_survey_openings_survey_position");

        // R4: one opening per device id inside a survey (the replace of R7 matches by it).
        builder.HasIndex(o => new { o.SurveyId, o.ClientId }).IsUnique().HasFilter("client_id IS NOT NULL").HasDatabaseName("ux_survey_openings_client_id");

        // The RESTRICT check before a product is deleted.
        builder.HasIndex(o => o.ProductId).HasFilter("product_id IS NOT NULL").HasDatabaseName("ix_survey_openings_product");
    }
}
