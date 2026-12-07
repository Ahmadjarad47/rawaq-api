// The Like calls are translated to SQL (LIKE on the trigram indexed columns), not run in .NET, so culture rules do not apply.
#pragma warning disable CA1304, CA1311
using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Common.Search;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Contacts.Common;

/// <summary>The contact book query shared by the list and the export: the search (R9) and the order by name.</summary>
internal static class ContactQueries
{
    public static IQueryable<Contact> Filtered(IApplicationDbContext db, string? q)
    {
        var contacts = db.Contacts.AsNoTracking();
        if (!SearchPattern.IsUsable(q))
        {
            return contacts;
        }

        var byName = SearchPattern.Contains(ArabicSearch.Normalize(q));
        if (SearchPattern.PhoneContains(q!) is { } byPhone)
        {
            return contacts.Where(c =>
                EF.Functions.Like(EF.Property<string>(c, "NameSearch"), byName, SearchPattern.EscapeCharacter) || EF.Functions.Like(EF.Property<string>(c, "PhoneDigits"), byPhone, SearchPattern.EscapeCharacter));
        }

        return contacts.Where(c => EF.Functions.Like(EF.Property<string>(c, "NameSearch"), byName, SearchPattern.EscapeCharacter));
    }

    public static IQueryable<Contact> ByName(this IQueryable<Contact> contacts) => contacts.OrderBy(c => c.Name).ThenBy(c => c.Id);
}
