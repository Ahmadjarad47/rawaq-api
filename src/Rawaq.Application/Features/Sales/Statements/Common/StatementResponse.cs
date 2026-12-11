using Rawaq.Application.Abstractions.Documents;

namespace Rawaq.Application.Features.Sales.Statements.Common;

/// <summary>
/// An account statement (spec 20 R21 to R23): the <c>Opening</c> balance (debit minus credit before <c>From</c>), the movements of the period with the running balance, the
/// orders with no invoice yet and the summary.
/// </summary>
public sealed record StatementResponse(
    StatementCustomer Customer,
    StatementProject? Project,
    DateOnly From,
    DateOnly To,
    decimal Opening,
    IReadOnlyList<StatementLine> Rows,
    IReadOnlyList<StatementPendingOrder> Uninvoiced,
    StatementSummary Summary);
