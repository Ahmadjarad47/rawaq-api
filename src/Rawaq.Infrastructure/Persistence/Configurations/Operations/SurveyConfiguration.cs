using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Crm;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence.Auditing;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class SurveyConfiguration : IEntityTypeConfiguration<Survey>
{
    public void Configure(EntityTypeBuilder<Survey> builder)
    {
        var statuses = string.Join(",", KebabCaseEnumConverter<SurveyStatus>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("surveys", Schemas.Operations, t =>
        {
            t.HasCheckConstraint("ck_surveys_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_surveys_contact_name", $"char_length(contact_name) BETWEEN {Survey.NameMinLength} AND {Survey.NameMaxLength}");
            t.HasCheckConstraint("ck_surveys_phone_digits", $"length(phone_digits) >= {Survey.MinPhoneDigits}");
            t.HasCheckConstraint("ck_surveys_address", $"char_length(address) BETWEEN {Survey.AddressMinLength} AND {Survey.AddressMaxLength}");
            t.HasCheckConstraint("ck_surveys_city", $"city IS NULL OR char_length(city) <= {Survey.CityMaxLength}");
            t.HasCheckConstraint("ck_surveys_surveyor", $"surveyor IS NULL OR char_length(surveyor) <= {Survey.SurveyorMaxLength}");
            t.HasCheckConstraint("ck_surveys_notes", $"notes IS NULL OR char_length(notes) <= {Survey.NotesMaxLength}");
            t.HasCheckConstraint("ck_surveys_converted", "status <> 'converted' OR converted_at IS NOT NULL");
            t.HasCheckConstraint("ck_surveys_cancelled", "status <> 'cancelled' OR cancelled_at IS NOT NULL");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.No).HasMaxLength(20);
        builder.Property(s => s.ContactName).HasMaxLength(Survey.NameMaxLength);
        builder.Property(s => s.Phone).HasMaxLength(CrmRules.PhoneMaxLength);
        builder.Property(s => s.Address).HasMaxLength(Survey.AddressMaxLength);
        builder.Property(s => s.City).HasMaxLength(Survey.CityMaxLength);
        builder.Property(s => s.VisitDate).HasColumnType("date");
        builder.Property(s => s.Surveyor).HasMaxLength(Survey.SurveyorMaxLength);
        builder.Property(s => s.Status).HasConversion<KebabCaseEnumConverter<SurveyStatus>>().HasMaxLength(10);
        builder.Property(s => s.Notes).HasMaxLength(Survey.NotesMaxLength);

        builder.Property<string>("PhoneDigits").HasColumnName("phone_digits")
            .HasComputedColumnSql("regexp_replace(phone, '[^0-9]', '', 'g')", stored: true)
            .ExcludeFromAudit();

        builder.HasOne<Customer>().WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Quote>().WithMany().HasForeignKey(s => s.QuoteId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Team>().WithMany().HasForeignKey(s => s.TeamId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(s => s.Openings).WithOne().HasForeignKey(o => o.SurveyId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Openings).UsePropertyAccessMode(PropertyAccessMode.Field);

        // R4: one survey per device id (a retry of the offline queue never makes a copy).
        builder.HasIndex(s => s.ClientId).IsUnique().HasFilter("client_id IS NOT NULL").HasDatabaseName("ux_surveys_client_id");
        builder.HasIndex(s => s.No).IsUnique().HasDatabaseName("ux_surveys_no");

        // The list by status, nearest visit first; the customer tab and the RESTRICT check before a customer is deleted; the team day grid and the team delete check.
        builder.HasIndex(s => new { s.Status, s.VisitDate }).IsDescending(false, true).HasDatabaseName("ix_surveys_status_visit");
        builder.HasIndex(s => s.CustomerId).HasDatabaseName("ix_surveys_customer");
        builder.HasIndex(s => new { s.TeamId, s.VisitDate }).HasDatabaseName("ix_surveys_team_visit");
        builder.HasIndex(s => s.QuoteId).HasFilter("quote_id IS NOT NULL").HasDatabaseName("ix_surveys_quote");
    }
}
