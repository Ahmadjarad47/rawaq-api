using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;
using Rawaq.Infrastructure.Persistence.Auditing;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Aftersales;

internal sealed class ServiceTicketConfiguration : IEntityTypeConfiguration<ServiceTicket>
{
    public void Configure(EntityTypeBuilder<ServiceTicket> builder)
    {
        var statuses = string.Join(",", KebabCaseEnumConverter<ServiceTicketStatus>.AllTexts.Select(s => $"'{s}'"));
        var sources = string.Join(",", KebabCaseEnumConverter<TicketSource>.AllTexts.Select(s => $"'{s}'"));
        var windows = string.Join(",", KebabCaseEnumConverter<JobWindow>.AllTexts.Select(s => $"'{s}'"));
        builder.ToTable("service_tickets", Schemas.Aftersales, t =>
        {
            t.HasCheckConstraint("ck_service_tickets_status", $"status IN ({statuses})");
            t.HasCheckConstraint("ck_service_tickets_source", $"source IN ({sources})");
            t.HasCheckConstraint("ck_service_tickets_visit_window", $"visit_window IS NULL OR visit_window IN ({windows})");
            t.HasCheckConstraint("ck_service_tickets_contact_name", $"char_length(contact_name) BETWEEN {ServiceTicket.NameMinLength} AND {ServiceTicket.NameMaxLength}");
            t.HasCheckConstraint("ck_service_tickets_description", $"char_length(description) BETWEEN {ServiceTicket.DescriptionMinLength} AND {ServiceTicket.DescriptionMaxLength}");
            t.HasCheckConstraint("ck_service_tickets_charge", "charge_amount IS NULL OR charge_amount >= 0");
            t.HasCheckConstraint("ck_service_tickets_charge_warranty", "charge_amount IS NULL OR charge_amount = 0 OR NOT in_warranty");
            t.HasCheckConstraint("ck_service_tickets_resolution_note", $"resolution_note IS NULL OR char_length(resolution_note) <= {ServiceTicket.NoteMaxLength}");
            t.HasCheckConstraint("ck_service_tickets_staff_note", $"staff_note IS NULL OR char_length(staff_note) <= {ServiceTicket.NoteMaxLength}");
            t.HasCheckConstraint("ck_service_tickets_scheduled", "status <> 'scheduled' OR (visit_date IS NOT NULL AND visit_window IS NOT NULL AND team_id IS NOT NULL)");
        });

        builder.HasKey(s => s.Id);
        builder.Property(s => s.No).HasMaxLength(20);
        builder.Property(s => s.Source).HasConversion<KebabCaseEnumConverter<TicketSource>>().HasMaxLength(10);
        builder.Property(s => s.Status).HasConversion<KebabCaseEnumConverter<ServiceTicketStatus>>().HasMaxLength(10);
        builder.Property(s => s.VisitWindow).HasConversion<KebabCaseEnumConverter<JobWindow>>().HasMaxLength(2);
        builder.Property(s => s.ContactName).HasMaxLength(ServiceTicket.NameMaxLength);
        builder.Property(s => s.ContactPhone).HasMaxLength(Rawaq.Domain.Crm.CrmRules.PhoneMaxLength);
        builder.Property(s => s.Description).HasMaxLength(ServiceTicket.DescriptionMaxLength);
        builder.Property(s => s.VisitDate).HasColumnType("date");
        builder.Property(s => s.ChargeAmount).HasPrecision(12, 3);
        builder.Property(s => s.ResolutionNote).HasMaxLength(ServiceTicket.NoteMaxLength);
        builder.Property(s => s.StaffNote).HasMaxLength(ServiceTicket.NoteMaxLength);

        builder.Property<string>("PhoneDigits").HasColumnName("contact_phone_digits")
            .HasComputedColumnSql("regexp_replace(contact_phone, '[^0-9]', '', 'g')", stored: true)
            .ExcludeFromAudit();

        builder.HasOne<Order>().WithMany().HasForeignKey(s => s.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DoorUnit>().WithMany().HasForeignKey(s => s.DoorUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Team>().WithMany().HasForeignKey(s => s.TeamId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.No).IsUnique().HasDatabaseName("ux_service_tickets_no");

        // One live (open or scheduled) ticket per door: a second request from the customer is added to it (R8).
        builder.HasIndex(s => s.DoorUnitId).IsUnique().HasFilter("status IN ('open','scheduled') AND door_unit_id IS NOT NULL").HasDatabaseName("ux_service_tickets_live_door");

        builder.HasIndex(s => new { s.Status, s.VisitDate }).HasDatabaseName("ix_service_tickets_status_visit");
        builder.HasIndex(s => s.OrderId).HasDatabaseName("ix_service_tickets_order");
        builder.HasIndex(s => new { s.TeamId, s.VisitDate }).HasDatabaseName("ix_service_tickets_team_visit");
        builder.HasIndex(s => s.CreatedAt).HasDatabaseName("ix_service_tickets_created");
    }
}
