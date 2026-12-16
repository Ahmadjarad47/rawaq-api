using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Crm;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence.Auditing;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Sales;

internal sealed class QuoteConfiguration : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        var statuses = string.Join(",", KebabCaseEnumConverter<QuoteStatus>.AllTexts.Select(s => $"'{s}'"));
        var sources = string.Join(",", KebabCaseEnumConverter<QuoteSource>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("quotes", Schemas.Sales, t =>
        {
            t.HasCheckConstraint("ck_quotes_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_quotes_source", $"source IN ({sources})");
            t.HasCheckConstraint("ck_quotes_customer_name", $"char_length(customer_name) BETWEEN 1 AND {Quote.NameMaxLength}");
            t.HasCheckConstraint("ck_quotes_phone_digits", $"length(phone_digits) >= {Quote.MinPhoneDigits}");
            t.HasCheckConstraint("ck_quotes_total", "total >= 0");
            t.HasCheckConstraint("ck_quotes_door_count", "door_count >= 0");
            t.HasCheckConstraint("ck_quotes_lost_reason", "lost_reason IS NULL OR status = 'lost'");
            t.HasCheckConstraint("ck_quotes_follow_up", "follow_up_at IS NULL OR status IN ('new','contacted')");
            t.HasCheckConstraint("ck_quotes_lost_note", $"lost_note IS NULL OR char_length(lost_note) <= {Quote.NoteMaxLength}");
            t.HasCheckConstraint("ck_quotes_reminders_sent", "reminders_sent >= 0");

            // converted and an order always go together (the foreign key to sales.orders RESTRICT is below, added with the orders part, 06).
            t.HasCheckConstraint("ck_quotes_converted_order", "(status = 'converted') = (order_id IS NOT NULL)");
        });

        builder.HasKey(q => q.Id);
        builder.Property(q => q.No).HasMaxLength(20);
        builder.Property(q => q.CustomerName).HasMaxLength(Quote.NameMaxLength);
        builder.Property(q => q.Phone).HasMaxLength(CrmRules.PhoneMaxLength);
        builder.Property(q => q.Email).HasMaxLength(CrmRules.EmailMaxLength);
        builder.Property(q => q.City).HasMaxLength(Quote.CityMaxLength);
        builder.Property(q => q.Notes).HasMaxLength(CrmRules.NotesMaxLength);
        builder.Property(q => q.Source).HasConversion<KebabCaseEnumConverter<QuoteSource>>().HasMaxLength(16);
        builder.Property(q => q.Status).HasConversion<KebabCaseEnumConverter<QuoteStatus>>().HasMaxLength(16);
        builder.Property(q => q.Eta).HasColumnType("date");
        builder.Property(q => q.Total).HasPrecision(12, 3);
        builder.Property(q => q.ValidUntil).HasColumnType("date");
        builder.Property(q => q.FollowUpAt).HasColumnType("date");
        builder.Property(q => q.LostReason).HasMaxLength(LookupCode.MaxLength);
        builder.Property(q => q.LostNote).HasMaxLength(Quote.NoteMaxLength);
        builder.Property(q => q.RemindersSent).HasDefaultValue((short)0);
        builder.Property(q => q.TrackingToken).HasMaxLength(32).ExcludeFromAudit();

        builder.Property<string>("PhoneDigits").HasColumnName("phone_digits")
            .HasComputedColumnSql("regexp_replace(phone, '[^0-9]', '', 'g')", stored: true)
            .ExcludeFromAudit();

        // R14: a converted quote points at its order; deleting an order that a quote points at is refused by the database (the delete command clears the link first).

        // Spec 21 R14: a quote made from a site survey points back at it; deleting the survey (only a draft or a cancelled one, which have no quotes) leaves the link empty.
        builder.HasOne<Survey>().WithMany().HasForeignKey(q => q.SurveyId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Order>().WithMany().HasForeignKey(q => q.OrderId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(q => q.Lines).WithOne().HasForeignKey(l => l.QuoteId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(q => q.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(q => q.No).IsUnique();
        builder.HasIndex(q => new { q.Status, q.CreatedAt }).IsDescending(false, true);
        builder.HasIndex(q => q.CreatedAt).IsDescending(true);
        builder.HasIndex(q => q.OrderId).IsUnique().HasFilter("order_id IS NOT NULL");
        builder.HasIndex(q => q.SurveyId).HasFilter("survey_id IS NOT NULL").HasDatabaseName("ix_quotes_survey");
        builder.HasIndex(q => q.FollowUpAt).HasFilter("status IN ('new','contacted')").HasDatabaseName("ix_quotes_follow_up");
        builder.HasIndex(q => q.ValidUntil).HasFilter("status IN ('new','contacted')").HasDatabaseName("ix_quotes_valid_until");
        builder.HasIndex(q => q.TrackingToken).IsUnique().HasFilter("tracking_token IS NOT NULL").HasDatabaseName("ux_quotes_tracking_token");
    }
}
