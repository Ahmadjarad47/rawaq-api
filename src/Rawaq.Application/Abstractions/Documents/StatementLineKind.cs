namespace Rawaq.Application.Abstractions.Documents;

/// <summary>What a row of an account statement is (JSON text: <c>invoice</c>, <c>payment</c>, <c>retention-release</c>): an invoice is a debit, a payment a credit, a retention release an information row with no amount.</summary>
public enum StatementLineKind
{
    Invoice = 0,
    Payment = 1,
    RetentionRelease = 2,
}
