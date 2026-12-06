using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rawaq.Domain.MasterData;

namespace Rawaq.Infrastructure.Persistence.Configurations;

/// <summary>
/// The pinned-kind pattern (README, section on lookups): a table that points at a lookup keeps its code in <c>&lt;x&gt;</c> and a hidden column
/// <c>&lt;x&gt;_kind</c> that can only hold the one kind, with a composite foreign key (kind, code) to <c>masterdata.lookups</c>. So a code can never
/// point at the wrong list, a delete of a used lookup is refused by the database (RESTRICT), and the usage counters read an indexed pair.
/// The kind is a shadow property named <c>&lt;Code property&gt;Kind</c>.
/// </summary>
internal static class PinnedLookupExtensions
{
    public static void HasPinnedLookup<T>(this EntityTypeBuilder<T> builder, string codeProperty, string kind)
        where T : class
    {
        var kindProperty = codeProperty + "Kind";
        builder.Property<string>(kindProperty).IsRequired().HasMaxLength(20).HasDefaultValue(kind);
        builder.HasOne<Lookup>()
            .WithMany()
            .HasForeignKey(kindProperty, codeProperty)
            .HasPrincipalKey(nameof(Lookup.Kind), nameof(Lookup.Code))
            .OnDelete(DeleteBehavior.Restrict);
    }

    /// <summary>The CHECK that pins the kind column: <c>&lt;column&gt;_kind = &lt;kind&gt;</c>.</summary>
    public static void HasPinnedKindCheck<T>(this TableBuilder<T> table, string tableName, string codeColumn, string kind)
        where T : class =>
        table.HasCheckConstraint($"ck_{tableName}_{codeColumn}_kind", $"{codeColumn}_kind = '{kind}'");
}
