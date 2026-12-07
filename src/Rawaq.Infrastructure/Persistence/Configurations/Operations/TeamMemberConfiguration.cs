using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    public void Configure(EntityTypeBuilder<TeamMember> builder)
    {
        builder.ToTable("team_members", Schemas.Operations, t => t.HasCheckConstraint("ck_team_members_name", $"char_length(name) BETWEEN 1 AND {Team.NameMaxLength}"));

        builder.HasKey(m => new { m.TeamId, m.Position });
        builder.Property(m => m.Position).HasColumnType("smallint");
        builder.Property(m => m.Name).HasMaxLength(Team.NameMaxLength);
    }
}
