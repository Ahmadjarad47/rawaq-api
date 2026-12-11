using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Documents;
using Rawaq.Domain.Common;
using Rawaq.Domain.MasterData;

namespace Rawaq.Application.Features.Sales.Statements.Common;

/// <summary>Reads what the statement PDF and Excel print: the statement itself, the company and contact details of the settings and the name of the customer type in the document language.</summary>
internal static class StatementDocumentLoader
{
    public static async Task<Result<StatementDocument>> LoadAsync(
        IApplicationDbContext db, StatementFilter filter, DocumentLanguage language, DateOnly today, CancellationToken cancellationToken)
    {
        var range = StatementRange.Resolve(filter.From, filter.To, today);
        if (range.IsFailure)
        {
            return range.Error;
        }

        var built = await StatementBuilder.BuildAsync(db, filter.CustomerId, range.Value.From, range.Value.To, filter.ProjectId, cancellationToken);
        if (built.IsFailure)
        {
            return built.Error;
        }

        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            return SettingsErrors.NotFound;
        }

        var statement = built.Value;
        var type = statement.Customer.Type;
        var typeName = await db.Lookups.AsNoTracking()
            .Where(l => l.Kind == LookupKinds.CustomerType && l.Code == type)
            .Select(l => language == DocumentLanguage.Ar ? l.NameAr : l.NameEn)
            .FirstOrDefaultAsync(cancellationToken) ?? type;
        return new StatementDocument(
            language, today, statement.Customer, typeName, statement.Project, statement.From, statement.To, statement.Opening,
            statement.Rows, statement.Uninvoiced, statement.Summary, settings.Company, settings.Contact);
    }

    /// <summary>
    /// <c>statement-&lt;customer&gt;-YYYY-MM-DD</c>: the Latin letters and digits of the customer's name with dashes between the words (the file name stays plain ASCII, so it is safe in a header);
    /// a name with none (Arabic) uses the first eight characters of the customer id.
    /// </summary>
    public static string BaseName(Guid customerId, string customerName, DateOnly today)
    {
        var chars = customerName.Select(c => c < 128 && char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-').ToArray();
        var slug = string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        return $"statement-{(slug.Length == 0 ? customerId.ToString("N")[..8] : slug)}-{today:yyyy-MM-dd}";
    }
}
