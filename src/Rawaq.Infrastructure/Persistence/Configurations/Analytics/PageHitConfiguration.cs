using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Analytics;

namespace Rawaq.Infrastructure.Persistence.Configurations.Analytics;

/// <summary>
/// <c>analytics.page_hits</c> for reading only. EF cannot express a partitioned table, so the table, its partitions and the BRIN index on <c>at</c> are raw SQL in the Analytics migration
/// (hence <c>ExcludeFromMigrations</c>); the writer uses binary COPY.
/// </summary>
internal sealed class PageHitConfiguration : IEntityTypeConfiguration<PageHit>
{
    public void Configure(EntityTypeBuilder<PageHit> builder)
    {
        builder.ToTable("page_hits", Schemas.Analytics, t => t.ExcludeFromMigrations());
        builder.HasNoKey();
        builder.Property(h => h.SessionId).HasMaxLength(64);
        builder.Property(h => h.Page).HasMaxLength(16);
        builder.Property(h => h.Source).HasMaxLength(16);
        builder.Property(h => h.Device).HasMaxLength(16);
        builder.Property(h => h.Region).HasMaxLength(16);
        builder.Property(h => h.Step).HasMaxLength(16);
        builder.Property(h => h.Day).HasColumnType("date");
    }
}
