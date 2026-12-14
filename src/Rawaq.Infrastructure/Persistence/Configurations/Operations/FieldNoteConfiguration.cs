using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Aftersales;
using Rawaq.Domain.Identity;
using Rawaq.Domain.Operations;

namespace Rawaq.Infrastructure.Persistence.Configurations.Operations;

internal sealed class FieldNoteConfiguration : IEntityTypeConfiguration<FieldNote>
{
    public void Configure(EntityTypeBuilder<FieldNote> builder)
    {
        builder.ToTable("field_notes", Schemas.Operations, t =>
        {
            t.HasCheckConstraint("ck_field_notes_owner", "num_nonnulls(job_id, ticket_id) = 1");
            t.HasCheckConstraint("ck_field_notes_text", $"char_length(text) BETWEEN 1 AND {FieldNote.TextMaxLength}");
            t.HasCheckConstraint("ck_field_notes_author_name", $"char_length(author_name) BETWEEN 1 AND {FieldNote.AuthorNameMaxLength}");
        });

        builder.HasKey(n => n.Id);
        builder.Property(n => n.Text).HasMaxLength(FieldNote.TextMaxLength);
        builder.Property(n => n.AuthorName).HasMaxLength(FieldNote.AuthorNameMaxLength);

        // Spec 17 section 2.1: a note goes with its job or visit; the author may be removed later (the name stays).
        builder.HasOne<Job>().WithMany().HasForeignKey(n => n.JobId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ServiceTicket>().WithMany().HasForeignKey(n => n.TicketId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(n => n.AuthorId).OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(n => new { n.JobId, n.CreatedAt }).HasDatabaseName("ix_field_notes_job").HasFilter("job_id IS NOT NULL");
        builder.HasIndex(n => new { n.TicketId, n.CreatedAt }).HasDatabaseName("ix_field_notes_ticket").HasFilter("ticket_id IS NOT NULL");
        builder.HasIndex(n => n.AuthorId).HasDatabaseName("ix_field_notes_author");
    }
}
