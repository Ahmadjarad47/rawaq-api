using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Operations;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        var kinds = string.Join(",", KebabCaseEnumConverter<TeamKind>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("teams", Schemas.Operations, t =>
        {
            t.HasCheckConstraint("ck_teams_name", $"char_length(name) BETWEEN 1 AND {Team.NameMaxLength}");
            t.HasCheckConstraint("ck_teams_name_en", $"name_en IS NULL OR char_length(name_en) <= {Team.NameMaxLength}");
            t.HasCheckConstraint("ck_teams_kind", $"kind IN ({kinds})");
            t.HasCheckConstraint("ck_teams_daily_capacity", $"daily_capacity BETWEEN {Team.MinCapacity} AND {Team.MaxCapacity}");
        });

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(Team.NameMaxLength);
        builder.Property(t => t.NameEn).HasMaxLength(Team.NameMaxLength);
        builder.Property(t => t.Kind).HasConversion<KebabCaseEnumConverter<TeamKind>>().HasMaxLength(12);
        builder.Property(t => t.Active).HasDefaultValue(true);
        builder.Property(t => t.DailyCapacity).HasColumnType("smallint").HasDefaultValue((short)Team.DefaultCapacity);

        builder.HasMany(t => t.Members).WithOne().HasForeignKey(m => m.TeamId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Members).UsePropertyAccessMode(PropertyAccessMode.Field);

        // The team list filters by kind and by active.
        builder.HasIndex(t => new { t.Kind, t.Active }).HasDatabaseName("ix_teams_kind");
    }
}
