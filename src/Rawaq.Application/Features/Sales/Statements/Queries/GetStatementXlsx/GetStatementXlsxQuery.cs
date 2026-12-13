using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Export;
using Rawaq.Application.Features.Sales.Statements.Common;

namespace Rawaq.Application.Features.Sales.Statements.Queries.GetStatementXlsx;

/// <summary>The designed statement workbook (spec 20 section 6.2, permission orders.export): two sheets, the movements with a running balance and the summary.</summary>
public sealed record GetStatementXlsxQuery(StatementFilter Filter) : IQuery<ExportFile>;
