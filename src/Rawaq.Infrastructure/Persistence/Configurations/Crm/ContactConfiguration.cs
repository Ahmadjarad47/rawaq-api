using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Infrastructure.Persistence.Auditing;

namespace Rawaq.Infrastructure.Persistence.Configurations.Crm;

internal sealed class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> builder)
    {
        builder.ToTable("contacts", Schemas.Crm, t =>
        {
            t.HasCheckConstraint("ck_contacts_name", $"char_length(name) BETWEEN 1 AND {Contact.NameMaxLength}");
            t.HasCheckConstraint("ck_contacts_phone_digits", $"length(phone_digits) >= {CrmRules.MinPhoneDigits}");
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).HasMaxLength(Contact.NameMaxLength);
        builder.Property(c => c.Phone).HasMaxLength(CrmRules.PhoneMaxLength);
        builder.Property(c => c.Role).HasMaxLength(Contact.RoleMaxLength);
        builder.Property(c => c.Company).HasMaxLength(Contact.CompanyMaxLength);
        builder.Property(c => c.Notes).HasMaxLength(CrmRules.NotesMaxLength);

        builder.Property<string>("NameSearch").HasColumnName("name_search")
            .HasComputedColumnSql(ArabicSearch.SqlTranslate("name"), stored: true)
            .ExcludeFromAudit();
        builder.Property<string>("PhoneDigits").HasColumnName("phone_digits")
            .HasComputedColumnSql("regexp_replace(phone, '[^0-9]', '', 'g')", stored: true)
            .ExcludeFromAudit();

        builder.HasIndex("NameSearch").HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.HasIndex("PhoneDigits").HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.HasIndex(c => c.Name);
    }
}
