using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Rawaq.Infrastructure.Persistence;
using Rawaq.Infrastructure.Persistence.Auditing;

namespace Rawaq.IntegrationTests.Foundation.Probe;

/// <summary>Adds the probe tables to the model in tests only (the migrations know nothing about them).</summary>
public sealed class ProbeModelCustomizer(ModelCustomizerDependencies dependencies) : RelationalModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);

        modelBuilder.Entity<ProbeItem>(b =>
        {
            b.ToTable("probe_items", "test");
            b.HasKey(e => e.Id);
            b.Property(e => e.Secret).ExcludeFromAudit();
        });
        modelBuilder.Entity<ProbeRestricted>(b =>
        {
            b.ToTable("probe_restricted", "test");
            b.HasKey(e => e.Id);
        });

        modelBuilder.Entity<ProbeOrder>(b =>
        {
            b.ToTable("probe_orders", "test");
            b.HasKey(e => e.Id);
        });

        ApplicationDbContext.ApplyEntityConventions(modelBuilder);
    }
}
