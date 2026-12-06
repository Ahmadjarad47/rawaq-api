using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Rawaq.Infrastructure.Persistence.Numbering;

internal sealed class NumberCounterConfiguration : IEntityTypeConfiguration<NumberCounter>
{
    public void Configure(EntityTypeBuilder<NumberCounter> builder)
    {
        builder.ToTable("counters", Schemas.Numbering, t => t.HasCheckConstraint("ck_counters_value", "value > 0"));
        builder.HasKey(c => new { c.Scope, c.Year });
        builder.Property(c => c.Scope).HasMaxLength(64);
    }
}
