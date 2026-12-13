using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Statements.Common;

namespace Rawaq.Application.Features.Sales.Statements.Queries.GetStatement;

/// <summary>The account statement of a customer (spec 20 R21 to R23), generated on every request and never cached.</summary>
public sealed record GetStatementQuery(StatementFilter Filter) : IQuery<StatementResponse>;
