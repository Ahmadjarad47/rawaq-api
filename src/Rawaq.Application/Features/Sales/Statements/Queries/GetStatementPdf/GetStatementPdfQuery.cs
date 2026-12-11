using Rawaq.Application.Abstractions.Documents;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Statements.Common;

namespace Rawaq.Application.Features.Sales.Statements.Queries.GetStatementPdf;

/// <summary>The designed statement PDF (spec 20 section 6.1, permission orders.view, <c>lang</c> ar or en), generated on every request and never cached.</summary>
public sealed record GetStatementPdfQuery(StatementFilter Filter, string? Lang) : IQuery<PdfFile>;
