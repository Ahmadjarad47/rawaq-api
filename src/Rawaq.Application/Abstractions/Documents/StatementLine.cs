namespace Rawaq.Application.Abstractions.Documents;

/// <summary>One movement of an account statement with the running <c>Balance</c> after it (debit minus credit, from the opening balance). <c>Ref</c> is the invoice number, the receipt number or the project number.</summary>
public sealed record StatementLine(
    DateOnly Date, StatementLineKind Kind, string Ref, string? OrderNo, string? ProjectNo, string? Phase, decimal Debit, decimal Credit, decimal Balance);
