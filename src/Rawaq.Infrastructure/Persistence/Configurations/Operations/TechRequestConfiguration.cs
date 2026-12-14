using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class TechRequestConfiguration : IEntityTypeConfiguration<TechRequest>
{
    public void Configure(EntityTypeBuilder<TechRequest> builder)
    {
        builder.ToTable("tech_requests", Schemas.Operations, t =>
            t.HasCheckConstraint("ck_tech_requests_operation", $"operation IN ({string.Join(',', TechOperations.All.Select(o => $"'{o}'"))})"));

        builder.HasKey(r => r.Key);
        builder.Property(r => r.Key).ValueGeneratedNever();
        builder.Property(r => r.Operation).HasMaxLength(16);

        // R13: the daily cleanup removes the old keys.
        builder.HasIndex(r => r.CreatedAt).HasDatabaseName("ix_tech_requests_created");
    }
}
