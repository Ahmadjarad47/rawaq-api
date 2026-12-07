using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Identity;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Crm;

internal sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        var kinds = string.Join(",", KebabCaseEnumConverter<ActivityKind>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("activities", Schemas.Crm, t =>
        {
            t.HasCheckConstraint("ck_activities_kind", $"kind IN ({kinds})");
            t.HasCheckConstraint("ck_activities_text", $"char_length(text) <= {Activity.TextMaxLength}");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.At).HasDefaultValueSql("now()");
        builder.Property(a => a.Kind).HasConversion<KebabCaseEnumConverter<ActivityKind>>().HasMaxLength(12);
        builder.Property(a => a.Text).HasMaxLength(Activity.TextMaxLength);
        builder.Property(a => a.TextEn).HasMaxLength(Activity.TextMaxLength);
        builder.Property(a => a.Ref).HasMaxLength(Activity.RefMaxLength);
        builder.Property(a => a.Topic).HasMaxLength(30);

        // The subject is only an id (the log outlives it); a deleted user leaves the line with no actor.
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.ActorId).OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(a => new { a.At, a.Id }).IsDescending(true, true);
        builder.HasIndex(a => new { a.Kind, a.At }).IsDescending(false, true);
    }
}
