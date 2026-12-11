using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;

namespace Rawaq.Application.Features.Crm.Contacts.Queries.ExportContacts;

/// <summary>The contact book (optionally filtered by the search text) as CSV: name, phone, role, company, notes. Not cached.</summary>
public sealed record ExportContactsQuery(string? Q, string? Format = null) : IQuery<ExportFile>;
