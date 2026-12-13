using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Identity;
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

        // Part 16: the user account of a member; a removed user leaves the member as a plain name.
        builder.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.SetNull);

        // Part 17 reads "my teams" by user (spec 16 section 2.5). A user at most once per team is a domain rule (R4): the members are rewritten in place, so a unique index could clash mid-save on a swap.
        builder.HasIndex(m => m.UserId).HasFilter("user_id IS NOT NULL").HasDatabaseName("ix_team_members_user");
    }
}
