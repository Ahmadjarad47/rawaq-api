using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.Files;
using Rawaq.Infrastructure.Persistence.Converters;

namespace Rawaq.Infrastructure.Persistence.Configurations.Files;

internal sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        static string List<TEnum>()
            where TEnum : struct, Enum => string.Join(",", KebabCaseEnumConverter<TEnum>.AllTexts.Select(s => $"'{s}'"));

        builder.ToTable("attachments", Schemas.Files, t =>
        {
            t.HasCheckConstraint("ck_attachments_owner_type", $"owner_type IN ({List<AttachmentOwnerType>()})");
            t.HasCheckConstraint("ck_attachments_kind", $"kind IN ({List<AttachmentKind>()})");
            t.HasCheckConstraint("ck_attachments_source", $"source IN ({List<AttachmentSource>()})");
            t.HasCheckConstraint("ck_attachments_signer_role", $"signer_role IS NULL OR signer_role IN ({List<SignerRole>()})");
            t.HasCheckConstraint("ck_attachments_content_type", $"content_type IN ('{AttachmentLimits.Jpeg}','{AttachmentLimits.Png}','{AttachmentLimits.Pdf}')");
            t.HasCheckConstraint("ck_attachments_size", "size > 0");
            t.HasCheckConstraint("ck_attachments_sha256", "sha256 ~ '^[0-9a-f]{64}$'");
            t.HasCheckConstraint("ck_attachments_original_name", $"char_length(original_name) BETWEEN 1 AND {Attachment.MaxNameLength}");
            t.HasCheckConstraint("ck_attachments_signer_name", $"signer_name IS NULL OR char_length(signer_name) BETWEEN {Attachment.SignerNameMin} AND {Attachment.SignerNameMax}");
            t.HasCheckConstraint("ck_attachments_signature", "(kind = 'signature') = (signer_name IS NOT NULL AND signer_role IS NOT NULL AND signed_at IS NOT NULL)");
            t.HasCheckConstraint("ck_attachments_signature_png", $"kind <> 'signature' OR content_type = '{AttachmentLimits.Png}'");
            t.HasCheckConstraint("ck_attachments_public_photo", "source = 'staff' OR kind = 'photo'");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.OwnerType).HasConversion<KebabCaseEnumConverter<AttachmentOwnerType>>().HasMaxLength(20);
        builder.Property(a => a.Kind).HasConversion<KebabCaseEnumConverter<AttachmentKind>>().HasMaxLength(10);
        builder.Property(a => a.Source).HasConversion<KebabCaseEnumConverter<AttachmentSource>>().HasMaxLength(10);
        builder.Property(a => a.SignerRole).HasConversion<KebabCaseEnumConverter<SignerRole>>().HasMaxLength(12);
        builder.Property(a => a.OriginalName).HasMaxLength(Attachment.MaxNameLength);
        builder.Property(a => a.ContentType).HasMaxLength(40);
        builder.Property(a => a.Sha256).HasMaxLength(64);
        builder.Property(a => a.StorageKey).HasMaxLength(200);
        builder.Property(a => a.ThumbnailKey).HasMaxLength(200);
        builder.Property(a => a.Caption).HasMaxLength(Attachment.MaxCaptionLength);
        builder.Property(a => a.SignerName).HasMaxLength(Attachment.SignerNameMax);
        builder.Ignore(a => a.Signer);
        builder.Ignore(a => a.IsDeleted);

        // The list and the counts of an owner (live files only); the daily clean-up of the soft-deleted ones; a stored key is never reused.
        builder.HasIndex(a => new { a.OwnerType, a.OwnerId, a.CreatedAt }).HasFilter("deleted_at IS NULL").HasDatabaseName("ix_attachments_owner");
        builder.HasIndex(a => a.DeletedAt).HasFilter("deleted_at IS NOT NULL").HasDatabaseName("ix_attachments_deleted");
        builder.HasIndex(a => a.StorageKey).IsUnique().HasDatabaseName("ux_attachments_storage_key");
    }
}
