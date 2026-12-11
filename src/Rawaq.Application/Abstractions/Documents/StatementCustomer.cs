namespace Rawaq.Application.Abstractions.Documents;

/// <summary>The customer of a statement: the <c>Type</c> is the customer-type code, <c>PaymentTermsDays</c> is the contractor term (0 when none).</summary>
public sealed record StatementCustomer(Guid Id, string Name, string Type, string? Phone, int PaymentTermsDays);
